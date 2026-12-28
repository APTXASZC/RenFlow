using System.Collections.Generic;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Player
{
    public enum PlayerViewMode
    {
        Personal = 0,
        Clan = 1,
        Village = 2,
        WorldObserver = 3
    }

    public enum PermissionScope
    {
        None = 0,
        PersonalControl = 1,
        ClanManagement = 2,
        VillageAdministration = 3,
        VillageMilitary = 4,
        VillageEconomy = 5,
        VillageFull = 6
    }

    public sealed class ManagementPermission
    {
        public EntityId TargetEntityId { get; set; } = EntityId.None;
        public PermissionScope Scope { get; set; } = PermissionScope.None;
        public bool IsDelegatedToNpc { get; set; }
        public EntityId DelegateCharacterId { get; set; } = EntityId.None;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(TargetEntityId);
            hasher.Write((int)Scope);
            hasher.Write(IsDelegatedToNpc);
            hasher.Write(DelegateCharacterId);
        }
    }

    /// <summary>
    /// 玩家档案与多视角权限模型，与底层世界模拟完全解耦。
    /// </summary>
    public sealed class PlayerProfile
    {
        public EntityId ControlledCharacterId { get; set; } = EntityId.None;
        public PlayerViewMode CurrentViewMode { get; set; } = PlayerViewMode.Personal;
        public EntityId SelectedEntityId { get; set; } = EntityId.None;
        public List<ManagementPermission> Permissions { get; set; } = new List<ManagementPermission>();

        public bool HasPermission(EntityId targetEntityId, PermissionScope requiredScope)
        {
            if (requiredScope == PermissionScope.None)
            {
                return true;
            }

            if (requiredScope == PermissionScope.PersonalControl && targetEntityId == ControlledCharacterId)
            {
                return true;
            }

            for (int i = 0; i < Permissions.Count; i++)
            {
                ManagementPermission p = Permissions[i];
                if (p.TargetEntityId != targetEntityId)
                {
                    continue;
                }

                if (p.Scope == requiredScope)
                {
                    return true;
                }

                if (p.Scope == PermissionScope.VillageFull &&
                    (requiredScope == PermissionScope.VillageAdministration ||
                     requiredScope == PermissionScope.VillageMilitary ||
                     requiredScope == PermissionScope.VillageEconomy))
                {
                    return true;
                }
            }

            return false;
        }

        public void GrantPermission(EntityId targetEntityId, PermissionScope scope)
        {
            for (int i = 0; i < Permissions.Count; i++)
            {
                if (Permissions[i].TargetEntityId == targetEntityId && Permissions[i].Scope == scope)
                {
                    return;
                }
            }

            Permissions.Add(new ManagementPermission
            {
                TargetEntityId = targetEntityId,
                Scope = scope
            });
        }

        public bool RevokePermission(EntityId targetEntityId, PermissionScope scope)
        {
            for (int i = Permissions.Count - 1; i >= 0; i--)
            {
                if (Permissions[i].TargetEntityId == targetEntityId && Permissions[i].Scope == scope)
                {
                    Permissions.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(ControlledCharacterId);
            hasher.Write((int)CurrentViewMode);
            hasher.Write(SelectedEntityId);
            hasher.Write(Permissions.Count);
            for (int i = 0; i < Permissions.Count; i++)
            {
                Permissions[i].WriteToHash(hasher);
            }
        }
    }
}
