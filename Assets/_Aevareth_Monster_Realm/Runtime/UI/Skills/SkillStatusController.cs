using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fourteen reusable markers, driven only by the completed combat snapshot.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillStatusController : MonoBehaviour
    {
        private const int SlotsPerFighter = 7;
        private readonly SkillStatusPresentation[] _views = new SkillStatusPresentation[14];
        private readonly BattleSkill[] _sources = new BattleSkill[14];
        private BattleSkillPresentationCatalog _catalog;
        private Image _player, _enemy;
        private BattleState _battle;
        private int _observedTurn = -1;
        public int ActiveCount
        {
            get { int count = 0; for (int i = 0; i < _views.Length; i++) if (_views[i] != null && _views[i].gameObject.activeSelf) count++; return count; }
        }
        public int PooledCount
        {
            get { int count = 0; for (int i = 0; i < _views.Length; i++) if (_views[i] != null) count++; return count; }
        }

        public void Configure(BattleSkillPresentationCatalog catalog, Image player, Image enemy)
        { _catalog = catalog; _player = player; _enemy = enemy; }

        public SkillStatusPresentation Find(bool enemy, StatusKind status)
        {
            int index = (enemy ? SlotsPerFighter : 0) + (int)status;
            if ((int)status < 0 || (int)status >= SlotsPerFighter) return null;
            var view = _views[index]; return view != null && view.gameObject.activeSelf ? view : null;
        }

        public void Synchronize(BattleState battle)
        {
            if (_battle != battle)
            {
                Clear(); _battle = battle; _observedTurn = -1;
                for (int i = 0; i < _sources.Length; i++) _sources[i] = null;
            }
            if (battle == null || battle.IsOver || !isActiveAndEnabled) { Clear(); return; }
            if (_observedTurn != battle.TurnNumber)
            {
                ObserveCast(battle.LastPlayerSkill, false);
                ObserveCast(battle.LastEnemySkill, true);
                _observedTurn = battle.TurnNumber;
            }
            SynchronizeFighter(battle, false, _player);
            SynchronizeFighter(battle, true, _enemy);
        }

        private void ObserveCast(BattleSkill skill, bool enemyCaster)
        {
            if (!SkillStatusPresentation.Supports(skill)) return;
            bool receiver = skill.Kind == SkillKind.Debuff ? !enemyCaster : enemyCaster;
            int slot = skill.Kind == SkillKind.Shield ? 0 : (int)skill.Status;
            _sources[(receiver ? SlotsPerFighter : 0) + slot] = skill;
        }

        private void SynchronizeFighter(BattleState battle, bool enemy, Image art)
        {
            int start = enemy ? SlotsPerFighter : 0;
            int count = 0;
            for (int slot = 0; slot < SlotsPerFighter; slot++)
                if (Turns(battle, enemy, slot) > 0) count++;
            int badge = 0;
            for (int slot = 0; slot < SlotsPerFighter; slot++)
            {
                int index = start + slot, turns = Turns(battle, enemy, slot);
                if (turns <= 0 || art == null)
                {
                    Hide(index);
                    if (turns <= 0) _sources[index] = null;
                    continue;
                }
                BattleSkill source = _sources[index];
                var prefab = source != null && _catalog != null ? _catalog.Find(source.Id) : null;
                var template = prefab != null ? prefab.GetComponentInChildren<SkillStatusPresentation>(true) : null;
                if (_views[index] == null)
                {
                    _views[index] = template != null ? Instantiate(template, art.transform.parent, false) :
                        SkillStatusPresentation.Create(art.transform.parent, source, Color.white);
                    if (_views[index] == null) continue;
                    _views[index].name = (enemy ? "Enemy " : "Player ") + (slot == 0 ? "Shield" : ((StatusKind)slot).ToString()) + " Status";
                }
                var view = _views[index];
                view.CopyDesign(template, source, (StatusKind)slot, slot == 0);
                // The authored fighter pivot is its visible feet. Follow that point independently of breathing/cast scale.
                var rect = view.rectTransform; rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                rect.pivot = Vector2.one * .5f; rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
                rect.position = art.rectTransform.position;
                float radius = Mathf.Clamp(art.rectTransform.rect.width * .3f, 90, enemy ? 140 : 180);
                view.SetStatus(turns, slot == 0 ? (enemy ? battle.EnemyShield : battle.PlayerShield) : 0, badge++, count, radius);
            }
        }

        private static int Turns(BattleState battle, bool enemy, int slot)
        {
            if ((enemy ? battle.EnemyHp : battle.PlayerHp) <= 0) return 0;
            if (slot != 0) return battle.GetStatusTurns(enemy, (StatusKind)slot);
            return (enemy ? battle.EnemyShield : battle.PlayerShield) > 0 ? (enemy ? battle.EnemyShieldTurns : battle.PlayerShieldTurns) : 0;
        }

        /// <summary>Follows the art; deliberately does not poll a future atomic BattleState during choreography.</summary>
        public void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            for (int i = 0; i < _views.Length; i++)
            {
                var view = _views[i]; if (view == null || !view.gameObject.activeSelf) continue;
                Image art = i >= SlotsPerFighter ? _enemy : _player;
                if (art == null || !art.isActiveAndEnabled) { Hide(i); continue; }
                view.rectTransform.position = art.rectTransform.position;
                view.Sample(time, reducedMotion, reducedFlash);
            }
        }

        public void Clear() { for (int i = 0; i < _views.Length; i++) Hide(i); }
        private void Hide(int index)
        {
            var view = _views[index]; if (view == null || !view.gameObject.activeSelf) return;
            view.ClearStatus(); view.gameObject.SetActive(false);
        }
        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] == null) continue;
                if (Application.isPlaying) Destroy(_views[i].gameObject); else DestroyImmediate(_views[i].gameObject);
                _views[i] = null;
            }
        }
    }
}
