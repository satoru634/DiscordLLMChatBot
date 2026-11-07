using System.Globalization;
using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;
using DiscordLLMChatBot.Resources;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// <see cref="IPresetService"/> の実装。プリセットは設定ファイル（<see cref="AppConfig.PresetSetting"/>）に保存する。
    /// 設定の読み書きと設定ファイルへの保存は 1 つのロックで保護する。
    /// 呼び出しのたびに、以前の設定からの移行と、既定のプリセットの補正を行う（仕様 7.3.3）。
    /// </summary>
    public sealed class PresetService : IPresetService
    {
        private readonly Setting<AppConfig> _config;
        private readonly IConversationHistoryStore _historyStore;
        private readonly Func<CultureInfo> _cultureProvider;
        private readonly object _lock = new object();

        /// <inheritdoc />
        public event EventHandler? PresetsChanged;

        /// <param name="config">アプリの設定</param>
        /// <param name="historyStore">会話履歴（プリセットを切り替えたチャンネルの履歴を消去する）</param>
        /// <param name="cultureProvider">現在の GUI の表示言語を返す関数（検証のメッセージ・複製の名前に使う）</param>
        public PresetService(Setting<AppConfig> config, IConversationHistoryStore historyStore, Func<CultureInfo> cultureProvider)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _historyStore = historyStore ?? throw new ArgumentNullException(nameof(historyStore));
            _cultureProvider = cultureProvider ?? throw new ArgumentNullException(nameof(cultureProvider));
        }

        /// <inheritdoc />
        public IReadOnlyList<PromptPreset> GetPresets()
        {
            lock (_lock)
            {
                return Data().Presets.Select(p => p.Clone()).ToArray();
            }
        }

        /// <inheritdoc />
        public PromptPreset GetDefaultPreset()
        {
            lock (_lock)
            {
                return DefaultCore(Data()).Clone();
            }
        }

        /// <inheritdoc />
        public PromptPreset? FindById(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            lock (_lock)
            {
                return FindByIdCore(Data(), id)?.Clone();
            }
        }

        /// <inheritdoc />
        public PromptPreset? FindByName(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            lock (_lock)
            {
                return FindByNameCore(Data(), name.Trim())?.Clone();
            }
        }

        /// <inheritdoc />
        public PromptPreset Resolve(PresetTarget target)
        {
            ArgumentNullException.ThrowIfNull(target);
            lock (_lock)
            {
                return ResolveCore(Data(), target).Clone();
            }
        }

        /// <inheritdoc />
        public string? ValidateName(string? name, string? excludeId = null)
        {
            lock (_lock)
            {
                return ValidateNameCore(Data(), name, excludeId);
            }
        }

        /// <inheritdoc />
        public string? ValidateDescription(string? description)
        {
            return (description?.Trim().Length ?? 0) > PromptPreset.MaxDescriptionLength
                ? Strings.Format("Preset_ErrorDescriptionTooLong", Culture, PromptPreset.MaxDescriptionLength)
                : null;
        }

        /// <inheritdoc />
        public PromptPreset Add(string name, string? description, string? prompt)
        {
            PromptPreset added;
            lock (_lock)
            {
                PresetSettingData data = Data();
                ThrowIfInvalid(data, name, description, excludeId: null);
                added = new PromptPreset
                {
                    Id = NewId(),
                    Name = name.Trim(),
                    Description = description?.Trim() ?? string.Empty,
                    Prompt = prompt ?? string.Empty,
                };
                data.Presets.Add(added);
                _config.Save();
            }

            OnChanged();
            return added.Clone();
        }

        /// <inheritdoc />
        public PromptPreset Update(string id, string name, string? description, string? prompt)
        {
            ArgumentNullException.ThrowIfNull(id);
            PromptPreset preset;
            lock (_lock)
            {
                PresetSettingData data = Data();
                preset = FindByIdCore(data, id) ?? throw NotFound(id);
                ThrowIfInvalid(data, name, description, excludeId: id);
                preset.Name = name.Trim();
                preset.Description = description?.Trim() ?? string.Empty;
                preset.Prompt = prompt ?? string.Empty;
                _config.Save();
            }

            OnChanged();
            return preset.Clone();
        }

        /// <inheritdoc />
        public PromptPreset Duplicate(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            PromptPreset copy;
            lock (_lock)
            {
                PresetSettingData data = Data();
                PromptPreset source = FindByIdCore(data, id) ?? throw NotFound(id);
                copy = new PromptPreset
                {
                    Id = NewId(),
                    Name = MakeCopyName(data, source.Name),
                    Description = source.Description,
                    Prompt = source.Prompt,
                };
                data.Presets.Add(copy);
                _config.Save();
            }

            OnChanged();
            return copy.Clone();
        }

        /// <inheritdoc />
        public void Delete(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            lock (_lock)
            {
                PresetSettingData data = Data();
                PromptPreset preset = FindByIdCore(data, id) ?? throw NotFound(id);
                if (preset.Id == data.DefaultPresetId)
                {
                    throw new InvalidOperationException(Strings.Get("Preset_ErrorDeleteDefault", Culture));
                }

                data.Presets.Remove(preset);

                // 削除したプリセットを使っていたチャンネルは、既定のプリセットに戻し、履歴を消去する（仕様 7.3・7.3.2）
                foreach (ulong channelId in data.ChannelPresets.Where(a => a.Value?.PresetId == id).Select(a => a.Key).ToArray())
                {
                    data.ChannelPresets.Remove(channelId);
                    _historyStore.Clear(channelId);
                }

                _config.Save();
            }

            OnChanged();
        }

        /// <inheritdoc />
        public void SetDefault(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            lock (_lock)
            {
                PresetSettingData data = Data();
                PromptPreset preset = FindByIdCore(data, id) ?? throw NotFound(id);
                if (data.DefaultPresetId == preset.Id)
                {
                    return;
                }

                data.DefaultPresetId = preset.Id;

                // 既定のプリセットに従うチャンネル・スレッド・DM は使うプリセットが変わるため、履歴を消去する（仕様 7.3.2）。
                // 自身に割り当てがあるチャンネルだけは残す（親チャンネルの割り当てを引き継ぐスレッドは、履歴からは見分けられないため消去する）
                ulong[] assigned = data.ChannelPresets
                    .Where(a => a.Value != null && FindByIdCore(data, a.Value.PresetId) != null)
                    .Select(a => a.Key)
                    .ToArray();
                _historyStore.ClearAllExcept(assigned);
                _config.Save();
            }

            OnChanged();
        }

        /// <inheritdoc />
        public IReadOnlyDictionary<ulong, ChannelPresetAssignment> GetAssignments()
        {
            lock (_lock)
            {
                PresetSettingData data = Data();
                return data.ChannelPresets
                    .Where(a => a.Value != null && FindByIdCore(data, a.Value.PresetId) != null)
                    .ToDictionary(a => a.Key, a => a.Value.Clone());
            }
        }

        /// <inheritdoc />
        public bool Assign(PresetTarget target, string presetId, string location)
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(presetId);
            if (target.IsDirectMessage)
            {
                // DM では常に既定のプリセットを使う（仕様 7.3）
                throw new ArgumentException("DM にはプリセットを割り当てられません。", nameof(target));
            }

            bool changed;
            lock (_lock)
            {
                PresetSettingData data = Data();
                PromptPreset preset = FindByIdCore(data, presetId) ?? throw NotFound(presetId);
                string before = ResolveCore(data, target).Id;
                data.ChannelPresets[target.ChannelId] = new ChannelPresetAssignment { PresetId = preset.Id, Location = location ?? string.Empty };
                changed = ClearHistoryIfChanged(data, target, before);
                _config.Save();
            }

            OnChanged();
            return changed;
        }

        /// <inheritdoc />
        public bool Unassign(PresetTarget target)
        {
            ArgumentNullException.ThrowIfNull(target);
            bool changed;
            lock (_lock)
            {
                PresetSettingData data = Data();
                string before = ResolveCore(data, target).Id;
                if (!data.ChannelPresets.Remove(target.ChannelId))
                {
                    return false;
                }

                changed = ClearHistoryIfChanged(data, target, before);
                _config.Save();
            }

            OnChanged();
            return changed;
        }

        // ── 内部処理（ロックの中で呼ぶ） ─────────────────────────────────

        private CultureInfo Culture => _cultureProvider();

        /// <summary>
        /// プリセットの設定を返す。足りない項目を補い、以前の設定からの移行と既定のプリセットの補正を行う（仕様 7.3.3）。
        /// 補った場合は設定ファイルに保存する。
        /// </summary>
        private PresetSettingData Data()
        {
            AppConfig config = _config.Data;
            bool changed = false;
            if (config.PresetSetting == null)
            {
                config.PresetSetting = new PresetSettingData();
                changed = true;
            }

            PresetSettingData data = config.PresetSetting;
            data.Presets ??= new List<PromptPreset>();
            data.ChannelPresets ??= new Dictionary<ulong, ChannelPresetAssignment>();
            data.Presets.RemoveAll(p => p == null);
            foreach (PromptPreset preset in data.Presets.Where(p => string.IsNullOrEmpty(p.Id)))
            {
                preset.Id = NewId();
                changed = true;
            }

            if (data.Presets.Count == 0)
            {
                // 以前の設定項目「システムプロンプト」（なければ表示言語の既定の文）から、既定のプリセットを作る
                CultureInfo culture = CultureInfo.GetCultureInfo(config.Language == "en" ? "en" : "ja");
                PromptPreset preset = new PromptPreset
                {
                    Id = NewId(),
                    Name = Strings.Get("Preset_DefaultName", culture),
                    Prompt = config.BotSetting.SystemPrompt ?? Strings.Get("BotSetting_DefaultSystemPrompt", culture),
                };
                data.Presets.Add(preset);
                data.DefaultPresetId = preset.Id;
                config.BotSetting.SystemPrompt = null;
                changed = true;
            }

            if (FindByIdCore(data, data.DefaultPresetId) == null)
            {
                data.DefaultPresetId = data.Presets[0].Id;
                changed = true;
            }

            if (changed)
            {
                _config.Save();
            }

            return data;
        }

        private static PromptPreset DefaultCore(PresetSettingData data) => FindByIdCore(data, data.DefaultPresetId) ?? data.Presets[0];

        private static PromptPreset? FindByIdCore(PresetSettingData data, string? id)
            => id == null ? null : data.Presets.FirstOrDefault(p => p.Id == id);

        private static PromptPreset? FindByNameCore(PresetSettingData data, string name)
            => data.Presets.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// 使うプリセットを決める（仕様 7.3.2）: DM は既定 → チャンネル（スレッド）の割り当て → 親チャンネルの割り当て → 既定。
        /// 割り当て先のプリセットがない割り当ては無視する。
        /// </summary>
        private static PromptPreset ResolveCore(PresetSettingData data, PresetTarget target)
        {
            if (!target.IsDirectMessage)
            {
                PromptPreset? own = AssignedPreset(data, target.ChannelId);
                if (own != null)
                {
                    return own;
                }

                if (target.ParentChannelId is ulong parentId && AssignedPreset(data, parentId) is PromptPreset inherited)
                {
                    return inherited;
                }
            }

            return DefaultCore(data);
        }

        private static PromptPreset? AssignedPreset(PresetSettingData data, ulong channelId)
            => data.ChannelPresets.TryGetValue(channelId, out ChannelPresetAssignment? assignment) && assignment != null
                ? FindByIdCore(data, assignment.PresetId)
                : null;

        /// <summary>使うプリセットが変わっていれば、そのチャンネルの会話履歴を消去する。</summary>
        private bool ClearHistoryIfChanged(PresetSettingData data, PresetTarget target, string beforeId)
        {
            if (ResolveCore(data, target).Id == beforeId)
            {
                return false;
            }

            _historyStore.Clear(target.ChannelId);
            return true;
        }

        private string? ValidateNameCore(PresetSettingData data, string? name, string? excludeId)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                return Strings.Get("Preset_ErrorNameEmpty", Culture);
            }

            if (trimmed.Length > PromptPreset.MaxNameLength)
            {
                return Strings.Format("Preset_ErrorNameTooLong", Culture, PromptPreset.MaxNameLength);
            }

            PromptPreset? existing = FindByNameCore(data, trimmed);
            return existing != null && existing.Id != excludeId
                ? Strings.Format("Preset_ErrorNameDuplicate", Culture, trimmed)
                : null;
        }

        private void ThrowIfInvalid(PresetSettingData data, string? name, string? description, string? excludeId)
        {
            string? error = ValidateNameCore(data, name, excludeId) ?? ValidateDescription(description);
            if (error != null)
            {
                throw new ArgumentException(error);
            }
        }

        /// <summary>
        /// 複製の名前（「〜のコピー」、重なる場合は「〜のコピー (2)」…）を作る。長すぎる場合は元の名前を切り詰める。
        /// </summary>
        private string MakeCopyName(PresetSettingData data, string sourceName)
        {
            for (int number = 1; ; number++)
            {
                string suffix = number == 1 ? string.Empty : $" ({number})";
                string baseName = sourceName;
                string candidate;
                while (true)
                {
                    candidate = Strings.Format("Preset_CopyName", Culture, baseName) + suffix;
                    if (candidate.Length <= PromptPreset.MaxNameLength || baseName.Length == 0)
                    {
                        break;
                    }

                    baseName = baseName[..^1];
                }

                if (FindByNameCore(data, candidate) == null)
                {
                    return candidate;
                }
            }
        }

        private KeyNotFoundException NotFound(string id)
            => new KeyNotFoundException(Strings.Format("Preset_ErrorNotFound", Culture, id));

        private static string NewId() => Guid.NewGuid().ToString("N");

        private void OnChanged() => PresetsChanged?.Invoke(this, EventArgs.Empty);
    }
}
