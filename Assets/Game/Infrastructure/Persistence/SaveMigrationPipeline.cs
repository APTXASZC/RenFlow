using System;
using System.Collections.Generic;
using System.IO;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Persistence
{
    /// <summary>
    /// 分域存档 JSON 文档包，用于存档迁移管线在不触碰业务对象前完成跨版本结构升级。
    /// </summary>
    public sealed class SaveDocumentBundle
    {
        public JsonObject Manifest { get; set; }
        public JsonObject World { get; set; }
        public JsonObject Entities { get; set; }
        public JsonObject Player { get; set; }
        public JsonObject History { get; set; }
    }

    public interface ISaveMigration
    {
        int FromVersion { get; }
        int ToVersion { get; }
        void Migrate(SaveDocumentBundle bundle);
    }

    /// <summary>
    /// 链式存档版本迁移管线（按 FromVersion -> ToVersion 逐级升级至 CurrentSchemaVersion）。
    /// </summary>
    public sealed class SaveMigrationPipeline
    {
        public const int CurrentSchemaVersion = 2;

        private readonly Dictionary<int, ISaveMigration> _migrations = new Dictionary<int, ISaveMigration>();

        public SaveMigrationPipeline()
        {
            RegisterBuiltInMigrations();
        }

        private void RegisterBuiltInMigrations()
        {
            Register(new SaveMigrationV1ToV2());
        }

        public void Register(ISaveMigration migration)
        {
            if (migration == null) throw new ArgumentNullException(nameof(migration));
            if (migration.ToVersion <= migration.FromVersion)
            {
                throw new ArgumentException("Migration ToVersion must be greater than FromVersion.", nameof(migration));
            }

            _migrations[migration.FromVersion] = migration;
        }

        public int MigrateToCurrent(SaveDocumentBundle bundle)
        {
            if (bundle == null || bundle.Manifest == null)
            {
                throw new ArgumentNullException(nameof(bundle));
            }

            int originalVersion = bundle.Manifest.GetRequiredInt("schemaVersion");
            if (originalVersion > CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    "Save schemaVersion " + originalVersion + " is newer than supported version " + CurrentSchemaVersion + ".");
            }

            int version = originalVersion;
            while (version < CurrentSchemaVersion)
            {
                if (!_migrations.TryGetValue(version, out ISaveMigration step))
                {
                    throw new InvalidDataException(
                        "No save migration registered from version " + version + " towards " + CurrentSchemaVersion + ".");
                }

                step.Migrate(bundle);
                version = step.ToVersion;
                bundle.Manifest.Set("schemaVersion", version);
            }

            return originalVersion;
        }
    }
}
