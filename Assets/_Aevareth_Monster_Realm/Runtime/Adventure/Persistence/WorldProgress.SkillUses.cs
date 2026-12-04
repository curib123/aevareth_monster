using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    internal readonly struct SkillUseRecord
    {
        internal readonly string MonsterId, SkillId;
        internal readonly int Spent;
        internal SkillUseRecord(string monsterId,string skillId,int spent)
        { MonsterId=monsterId; SkillId=skillId; Spent=spent; }
    }
    public sealed partial class WorldProgress
    {
        private readonly Dictionary<string,SkillUseRecord> _skillUses = new Dictionary<string,SkillUseRecord>(StringComparer.Ordinal);
        private void InitializeSkillUses(IEnumerable<SkillUseRecord> records)
        { if(records!=null) foreach(var r in records)
            { string current=BattleSkills.MigrateRetiredId(r.SkillId);
              if(string.IsNullOrEmpty(current))continue;
              string key=NodeKey(r.MonsterId,current);
              int spent=_skillUses.TryGetValue(key,out var previous)?Math.Max(previous.Spent,r.Spent):r.Spent;
              _skillUses[key]=new SkillUseRecord(r.MonsterId,current,spent); } }
        public int GetSkillUses(string monsterId,BattleSkill skill)
        {
            if(string.IsNullOrEmpty(monsterId) || skill==null) return 0;
            return _skillUses.TryGetValue(NodeKey(monsterId,skill.Id),out var record) ? Math.Max(0,skill.MaxUses-record.Spent) : skill.MaxUses;
        }
        internal IEnumerable<SkillUseRecord> SkillUses => _skillUses.Values;
        public bool HasMissingSkillUses(MonsterDefinition monster) => SkillRecoveryCharges(monster) > 0;
        internal int SkillRecoveryCharges(MonsterDefinition monster)
        {
            int missing = 0;
            foreach (string id in GetKnownSkillIds(monster))
            {
                var skill = BattleSkills.Find(id);
                if (skill != null) missing = Math.Max(missing, skill.MaxUses - GetSkillUses(monster.Id, skill));
            }
            return missing;
        }
        internal bool RecoverSkillCharges(MonsterDefinition monster, int charges)
        {
            bool changed = false;
            foreach (string id in GetKnownSkillIds(monster))
            {
                var skill = BattleSkills.Find(id);
                if (skill == null) continue;
                int missing = skill.MaxUses - GetSkillUses(monster.Id, skill);
                if (missing <= 0 || charges <= 0) continue;
                SetSkillSpent(monster.Id, skill, Math.Max(0, missing - charges));
                changed = true;
            }
            return changed;
        }
        internal void SetSkillSpent(string monsterId,BattleSkill skill,int spent)
        { _skillUses[NodeKey(monsterId,skill.Id)]=new SkillUseRecord(monsterId,skill.Id,Math.Max(0,spent)); }
        internal void RestoreSkillUses(string monsterId)
        {
            var keys=new List<string>();
            foreach(var r in _skillUses) if(r.Value.MonsterId==monsterId && BattleSkills.Find(r.Value.SkillId)!=null) keys.Add(r.Key);
            foreach(string key in keys) _skillUses.Remove(key);
        }
        internal IReadOnlyDictionary<string,int> GetBattleSkillUses(MonsterDefinition monster)
        {
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var skill in GetEquippedSkills(monster)) if(skill!=null) result.Add(skill.Id,GetSkillUses(monster.Id,skill));
            return result;
        }
    }
}
