using DiscordLLMChatBot.Common;
using DiscordLLMChatBot.Models;

namespace DiscordLLMChatBot.Services
{
    /// <summary>
    /// ツールとコマンドの権限を、設定ファイル（<see cref="AppConfig.PermissionSetting"/>）に読み書きし、判定する（仕様 7.5）。
    /// 設定の一覧は 1 つのロックで保護し、保存した値は複製してから受け渡すため、
    /// 呼び出し側が受け取った値を変更しても設定には影響しない。
    /// </summary>
    public sealed class PermissionService : IPermissionService
    {
        private readonly Setting<AppConfig> _config;
        private readonly object _lock = new object();

        /// <inheritdoc/>
        public event EventHandler<PermissionChangedEventArgs>? PermissionChanged;

        /// <param name="config">アプリの設定</param>
        public PermissionService(Setting<AppConfig> config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <inheritdoc/>
        public FeaturePermission GetPermission(FeatureKind kind, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            lock (_lock)
            {
                return GetStored(kind, name)?.Clone() ?? BuiltInPermissions.GetDefault(kind, name);
            }
        }

        /// <inheritdoc/>
        public bool HasCustomPermission(FeatureKind kind, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            lock (_lock)
            {
                return GetStored(kind, name) is not null;
            }
        }

        /// <inheritdoc/>
        public void SetPermission(FeatureKind kind, string name, FeaturePermission permission)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(permission);
            lock (_lock)
            {
                GetDictionary(kind)[name] = permission.Clone();
                _config.Save();
            }
            PermissionChanged?.Invoke(this, new PermissionChangedEventArgs(kind, name));
        }

        /// <inheritdoc/>
        public void ResetPermission(FeatureKind kind, string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            lock (_lock)
            {
                if (!GetDictionary(kind).Remove(name))
                {
                    return;
                }
                _config.Save();
            }
            PermissionChanged?.Invoke(this, new PermissionChangedEventArgs(kind, name));
        }

        /// <inheritdoc/>
        public bool IsAllowed(FeatureKind kind, string name, PermissionContext context)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(context);
            lock (_lock)
            {
                FeaturePermission permission = GetStored(kind, name) ?? BuiltInPermissions.GetDefault(kind, name);
                return PermissionEvaluator.IsAllowed(permission, kind, context);
            }
        }

        private FeaturePermission? GetStored(FeatureKind kind, string name)
            => GetDictionary(kind).TryGetValue(name, out FeaturePermission? permission) ? permission : null;

        /// <summary>
        /// 種類に対応する一覧を返す。設定ファイルで null になっていた場合は、空の一覧を作り直す。
        /// </summary>
        private Dictionary<string, FeaturePermission> GetDictionary(FeatureKind kind)
        {
            AppConfig data = _config.Data;
            PermissionSettingData setting = data.PermissionSetting ??= new PermissionSettingData();
            return kind switch
            {
                FeatureKind.Command => setting.Commands ??= new Dictionary<string, FeaturePermission>(StringComparer.Ordinal),
                FeatureKind.Tool => setting.Tools ??= new Dictionary<string, FeaturePermission>(StringComparer.Ordinal),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
            };
        }
    }
}
