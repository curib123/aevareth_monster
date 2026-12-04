using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fourteen reusable status views driven by confirmed combat and presentation boundaries.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillStatusController : MonoBehaviour
    {
        private const int SlotsPerFighter = 7;
        [SerializeField] private RectTransform _statusRoot;
        [Tooltip("Multiplier for the buff, debuff and shield sprites. Effects are kept inside the screen's width.")]
        [SerializeField, Range(1f, 4f)] private float _effectScale = 3f;
        [Tooltip("HUD panels that effects must not cover, such as the two health panels. Effects shrink to fit beneath them.")]
        [SerializeField] private RectTransform[] _keepClear = System.Array.Empty<RectTransform>();
        private readonly Vector3[] _corners = new Vector3[4];
        private const float EdgeMargin = 10f, KeepClearMargin = 6f;

        /// <summary>The lowest local-space bottom edge of a keep-clear panel that sits above this view's monster, or infinity.</summary>
        private float KeepClearTop(SkillStatusPresentation view, float visibleTop)
        {
            float top = float.PositiveInfinity, reach = _effectScale * 180f;
            for (int i = 0; i < _keepClear.Length; i++)
            {
                var area = _keepClear[i];
                if (area == null || !area.gameObject.activeInHierarchy) continue;
                area.GetWorldCorners(_corners);
                float left = float.PositiveInfinity, right = float.NegativeInfinity, bottom = float.PositiveInfinity;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 local = view.rectTransform.InverseTransformPoint(_corners[c]);
                    left = Mathf.Min(left, local.x); right = Mathf.Max(right, local.x); bottom = Mathf.Min(bottom, local.y);
                }
                if (bottom <= visibleTop || right < -reach || left > reach) continue; // below the monster, or beside the effect
                top = Mathf.Min(top, bottom - KeepClearMargin);
            }
            return top;
        }
        private readonly SkillStatusPresentation[] _views = new SkillStatusPresentation[14];
        private readonly BattleSkill[] _sources = new BattleSkill[14];
        private readonly SkillStatusPresentation[] _templates = new SkillStatusPresentation[14];
        private readonly System.Collections.Generic.Dictionary<int,BattleSkill[]> _fighterSources = new System.Collections.Generic.Dictionary<int,BattleSkill[]>();
        private readonly System.Collections.Generic.Dictionary<int,string> _fighterItemSources = new System.Collections.Generic.Dictionary<int,string>();
        private BattleSkillPresentationCatalog _catalog;
        private Image _player, _enemy;
        private BattleStageLayout _layout;
        private BattleState _battle;
        private int _observedTurn = -1;
        private int _observedPlayer = -1, _observedEnemy = -1;
        private int _deployedBuffPlayer = -1;
        public int ActiveCount
        {
            get { int count = 0; for (int i = 0; i < _views.Length; i++) if (_views[i] != null && _views[i].gameObject.activeSelf && _views[i].HasStatus) count++; return count; }
        }
        /// <summary>
        /// HUD-only, compact summary of the active combat statuses. The source
        /// counters still come from the authoritative hit-based battle state.
        /// No more counter text is drawn beside the monster VFX.
        /// </summary>
        public string HudSummary(bool enemy, bool richText = false)
        {
            int start = enemy ? SlotsPerFighter : 0;
            string first = null, second = null;
            int overflow = 0;
            for (int i = start; i < start + SlotsPerFighter; i++)
            {
                var view = _views[i];
                if (view == null || !view.gameObject.activeSelf || !view.HasStatus) continue;
                string label = view.CounterText;
                if (string.IsNullOrWhiteSpace(label)) continue;
                if (richText) label = "<color=" + (view.IsBeneficial ? HelpfulColor : HarmfulColor) + ">" + label + "</color>";
                if (first == null) first = label;
                else if (second == null) second = label;
                else overflow++;
            }
            // One short line per effect, so each reads at a glance: "YOU  Attack Up · 3 hits left".
            // Do not create a temporary List<string> each time the HUD refreshes.
            if (first == null) return string.Empty;
            string tag = enemy ? "FOE  " : "YOU  ";
            if (second == null) return tag + first;
            string more = overflow > 0 ? "  +" + overflow + " more" : string.Empty;
            return tag + first + "\n" + tag + second + more;
        }

        private const string HelpfulColor = "#A4EDA0", HarmfulColor = "#FF9C8C";

        /// <summary>The confirmed, currently displayed effect; never reads a future atomic combat snapshot.</summary>
        public SkillRole? HudRole(bool enemy)
        {
            int start = enemy ? SlotsPerFighter : 0;
            for (int i = start; i < start + SlotsPerFighter; i++)
            {
                var view = _views[i];
                if (view != null && view.gameObject.activeSelf && view.HasStatus)
                    return view.IsShield ? SkillRole.Shield : view.IsBeneficial ? SkillRole.Buff : SkillRole.Debuff;
            }
            return null;
        }

        public int PooledCount
        {
            get { int count = 0; for (int i = 0; i < _views.Length; i++) if (_views[i] != null) count++; return count; }
        }

        public void Configure(BattleSkillPresentationCatalog catalog, Image player, Image enemy, BattleStageLayout layout = null)
        { _catalog = catalog; _player = player; _enemy = enemy; _layout=layout; }

        public SkillStatusPresentation Find(bool enemy, StatusKind status)
        {
            int index = (enemy ? SlotsPerFighter : 0) + (int)status;
            if ((int)status < 0 || (int)status >= SlotsPerFighter) return null;
            var view = _views[index]; return view != null && view.gameObject.activeSelf && view.HasStatus ? view : null;
        }

        public void Synchronize(BattleState battle)
        {
            if (_battle != battle)
            {
                Clear(); _battle = battle; _observedTurn = -1;
                _observedPlayer = _observedEnemy = -1;
                _deployedBuffPlayer = -1;
                _fighterSources.Clear();
                _fighterItemSources.Clear();
                for (int i = 0; i < _sources.Length; i++) _sources[i] = null;
            }
            if (battle == null || battle.IsOver || !isActiveAndEnabled) { Clear(); return; }
            if (_observedPlayer != battle.ActivePlayerIndex)
            { ChangeFighter(false,_observedPlayer,battle.ActivePlayerIndex); _observedPlayer = battle.ActivePlayerIndex; }
            if (_observedEnemy != battle.ActiveEnemyIndex)
            { ChangeFighter(true,_observedEnemy,battle.ActiveEnemyIndex); _observedEnemy = battle.ActiveEnemyIndex; }
            if (_observedTurn != battle.TurnNumber)
            {
                ObserveCast(battle.LastPlayerSkill, false, battle, false);
                ObserveCast(battle.LastEnemySkill, true, battle, false);
                _observedTurn = battle.TurnNumber;
            }
            SynchronizeFighter(battle, false, _player);
            SynchronizeFighter(battle, true, _enemy);
        }

        private void ChangeFighter(bool enemy,int previous,int next)
        {
            int start=enemy?SlotsPerFighter:0,side=enemy?1:0;
            for (int i = 0; i < SlotsPerFighter; i++)
            {
                if (!enemy && next == _deployedBuffPlayer && _views[i]?.BuffIndicators != null) continue;
                Hide(start + i);
            }
            if (!enemy) _deployedBuffPlayer = -1;
            if(previous>=0)
            {
                int key=previous*2+side;
                if(!_fighterSources.TryGetValue(key,out var remembered))_fighterSources[key]=remembered=new BattleSkill[SlotsPerFighter];
                System.Array.Copy(_sources,start,remembered,0,SlotsPerFighter);
            }
            System.Array.Clear(_sources,start,SlotsPerFighter);
            if(_fighterSources.TryGetValue(next*2+side,out var restored))System.Array.Copy(restored,0,_sources,start,SlotsPerFighter);
        }

        private void ObserveCast(BattleSkill skill, bool enemyCaster, BattleState battle, bool playerPhase)
        {
            if (!SkillStatusPresentation.Supports(skill)) return;
            bool receiver = skill.Kind == SkillKind.Debuff ? !enemyCaster : enemyCaster;
            int slot = skill.Kind == SkillKind.Shield ? 0 : (int)skill.Status;
            int start = receiver ? SlotsPerFighter : 0;
            // One Buff, Debuff or Shield per monster: at the confirmed cast marker the receiver's previous effect, of any
            // kind, is discarded before the new one is revealed. An effect that is still active (a debuff blocked by the
            // shield leaves that shield in place) keeps its view and source.
            for (int sibling = 0; sibling < SlotsPerFighter; sibling++)
            {
                if (sibling == slot || (battle != null && Turns(battle, receiver, sibling, playerPhase) > 0)) continue;
                Hide(start + sibling);
                _sources[start + sibling] = null;
            }
            _sources[start + slot] = skill;
            if (Turns(battle, receiver, slot, playerPhase) > 0)
                _fighterItemSources.Remove(FighterKey(battle, receiver));
        }

        private void SynchronizeFighter(BattleState battle, bool enemy, Image art, int onlySlot = -1, bool playerPhase = false)
        {
            int start = enemy ? SlotsPerFighter : 0;
            int count = 0;
            int active = -1;
            for (int slot = 0; slot < SlotsPerFighter; slot++)
            {
                if (Turns(battle, enemy, slot, playerPhase) <= 0) continue;
                count++;
                active = slot;
            }
            int badge = 0;
            for (int slot = 0; slot < SlotsPerFighter; slot++)
            {
                if(onlySlot>=0 && slot!=onlySlot)continue;
                int index = start + slot, turns = Turns(battle, enemy, slot, playerPhase);
                if (turns <= 0 || art == null)
                {
                    // An expired effect may play its normal exit. A REPLACED effect (any other
                    // effect is now active on this monster) disappears immediately instead of
                    // overlapping its replacement, including item replacements.
                    bool replaced = active >= 0 && slot != active;
                    Hide(index, !replaced);
                    if (turns <= 0) _sources[index] = null;
                    continue;
                }
                _fighterItemSources.TryGetValue(FighterKey(battle, enemy), out string itemStyle);
                BattleSkill source = itemStyle == null ? _sources[index] : null;
                if (itemStyle == null)
                    source = battle.GetBuffSource(enemy, (StatusKind)slot, playerPhase) ?? source;
                if (itemStyle == null && source == null && !playerPhase && slot <= (int)StatusKind.Focus)
                {
                    var savedSource = BattleSkills.Find(battle.GetSupportSkillId(enemy));
                    if (savedSource != null && (slot == 0 ? savedSource.Kind == SkillKind.Shield :
                        savedSource.Kind == SkillKind.Buff && (int)savedSource.Status == slot))
                        _sources[index] = source = savedSource;
                }
                if (itemStyle == null && source == null && slot == (int)StatusKind.Poison && _catalog != null)
                {
                    // Older checkpoints keep Poison counters without cast history; only an unambiguous source is safe.
                    foreach (var candidate in BattleSkills.All)
                    {
                        if (candidate.Kind != SkillKind.Debuff || candidate.Status != StatusKind.Poison) continue;
                        if (source != null) { source = null; break; }
                        source = candidate;
                    }
                    _sources[index] = source;
                }
                var prefab = source != null && _catalog != null ? _catalog.Find(source.Id) : null;
                var template = prefab != null ? prefab.GetComponentInChildren<SkillStatusPresentation>(true) : null;
                // A new source can have a different authored hierarchy. Instantiate that template,
                // rather than retaining another skill's art or creating fixed visual children at runtime.
                if(_views[index]!=null && _templates[index]!=template)
                {
                    _views[index].ClearStatus(); _views[index].gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(_views[index].gameObject); else DestroyImmediate(_views[index].gameObject);
                    _views[index]=null;
                }
                if (_views[index] == null)
                {
                    Transform parent = _statusRoot != null ? _statusRoot : art.transform.parent;
                    _views[index] = template != null ? Instantiate(template, parent, false) :
                        SkillStatusPresentation.Create(parent, source, Color.white);
                    if (_views[index] == null) continue;
                    _templates[index]=template;
                    _views[index].name = (enemy ? "Enemy " : "Player ") + (slot == 0 ? "Shield" : ((StatusKind)slot).ToString()) + " Status";
                }
                var view = _views[index];
                view.CopyDesign(template, source, (StatusKind)slot, slot == 0);
                // The authored fighter pivot is its visible feet. Follow that point independently of breathing/cast scale.
                var rect = view.rectTransform; rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
                rect.pivot = Vector2.one * .5f; rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
                rect.position = art.rectTransform.position;
                FitArtwork(view,art);
                float radius = Mathf.Clamp(art.rectTransform.rect.width * .3f, 90, enemy ? 140 : 180);
                int shield=playerPhase?battle.StatusAfterPlayerAction(enemy).Shield:enemy?battle.EnemyShield:battle.PlayerShield;
                view.SetStatus(turns, slot == 0 ? shield : 0, badge++, count, radius, Hits(battle, enemy, slot, playerPhase) > 0);
                view.BindEnergy(art, itemStyle ?? (source != null ? source.Id : "status-" + (slot == 0 ? "Shield" : ((StatusKind)slot).ToString())));
            }
        }

        private static int FighterKey(BattleState battle, bool enemy) => (enemy ? battle.ActiveEnemyIndex : battle.ActivePlayerIndex) * 2 + (enemy ? 1 : 0);

        public void ClearPlayerBuffForSwitch()
        {
            _deployedBuffPlayer = -1;
            for (int slot = (int)StatusKind.Empower; slot <= (int)StatusKind.Focus; slot++)
                if (_views[slot]?.BuffIndicators != null) Hide(slot);
        }

        public void PresentPlayerBuffAfterDeployment(BattleState battle, bool playerPhase)
        {
            if (battle == null || battle != _battle) return;
            _deployedBuffPlayer = battle.ActivePlayerIndex;
            for (int slot = (int)StatusKind.Empower; slot <= (int)StatusKind.Focus; slot++)
                if (battle.GetBuffSource(false, (StatusKind)slot, playerPhase) != null)
                    SynchronizeFighter(battle, false, _player, slot, playerPhase);
        }

        public void BeginItemReplacementFade(ItemDefinition item, int targetIndex, float seconds, bool reducedMotion)
        {
            if (reducedMotion || _battle == null || item == null ||
                (item.Effect != ItemEffect.Empower && item.Effect != ItemEffect.Weaken && item.Effect != ItemEffect.Shield)) return;
            bool enemy = item.Effect == ItemEffect.Weaken;
            if (!enemy && targetIndex != _battle.ActivePlayerIndex) return;
            int start = enemy ? SlotsPerFighter : 0;
            for (int i = start; i < start + SlotsPerFighter; i++)
                _views[i]?.BeginReplaceFade(seconds);
        }

        /// <summary>Remember accepted presentation identity even if the screen is interrupted before activation.</summary>
        public void RememberItemSource(BattleState battle, ItemDefinition item, int targetIndex)
        {
            if (battle == null || battle != _battle || item == null || item.Effect == ItemEffect.Capture) return;
            bool enemy = item.Effect == ItemEffect.Weaken;
            int key = enemy ? FighterKey(battle, true) : targetIndex * 2;
            bool support = item.Effect == ItemEffect.Empower || item.Effect == ItemEffect.Weaken || item.Effect == ItemEffect.Shield;
            if (support)
            {
                _fighterItemSources[key] = item.Id;
                if (_fighterSources.TryGetValue(key, out var remembered)) System.Array.Clear(remembered, 0, remembered.Length);
            }
            if (!enemy && targetIndex != battle.ActivePlayerIndex) return;
            if (support) System.Array.Clear(_sources, enemy ? SlotsPerFighter : 0, SlotsPerFighter);
        }

        /// <summary>Items reveal the saved player-action snapshot at activation, before the enemy response.</summary>
        public void PresentItemActivation(BattleState battle, ItemDefinition item, int targetIndex)
        {
            if (battle == null || battle != _battle || item == null || item.Effect == ItemEffect.Capture) return;
            RememberItemSource(battle, item, targetIndex);
            bool enemy = item.Effect == ItemEffect.Weaken;
            if (!enemy && targetIndex != battle.ActivePlayerIndex) return;
            SynchronizeFighter(battle, enemy, enemy ? _enemy : _player, -1, true);
        }

        /// <summary>
        /// A new buff, debuff or shield replaces the receiving monster's current effect of any kind (one effect per
        /// monster). Fade that effect out quietly just before the activation marker so it is gone, rather than cut, when
        /// the new effect is revealed. A debuff may still be blocked by the receiver's shield at contact, so a shield is
        /// never pre-faded by a debuff: if the debuff lands, the shield is removed at the marker instead.
        /// Idempotent per effect; reduced motion keeps the immediate removal.
        /// </summary>
        public void BeginReplacementFade(BattleSkill skill, bool enemyCaster, float seconds, bool reducedMotion)
        {
            if (reducedMotion || !SkillStatusPresentation.Supports(skill)) return;
            bool receiver = skill.Kind == SkillKind.Debuff ? !enemyCaster : enemyCaster;
            int start = receiver ? SlotsPerFighter : 0, slot = SlotOf(skill);
            for (int previous = 0; previous < SlotsPerFighter; previous++)
            {
                var view = _views[start + previous];
                if (view == null || !view.gameObject.activeSelf || (previous == 0 && skill.Kind == SkillKind.Debuff)) continue;
                if (previous == slot && (skill.Kind != SkillKind.Shield || string.IsNullOrEmpty(view.SourceSkillId) ||
                    view.SourceSkillId == skill.Id)) continue;
                view.BeginReplaceFade(seconds);
            }
        }

        private static int SlotOf(BattleSkill skill) => skill.Kind == SkillKind.Shield ? 0 : (int)skill.Status;

        /// <summary>Restores any effect that began a replacement fade when the replacing cast does not resolve.</summary>
        public void CancelReplacementFade()
        {
            for (int i = 0; i < _views.Length; i++)
                if (_views[i] != null && _views[i].IsReplacing) _views[i].CancelReplaceFade();
        }

        /// <summary>Reveal only this confirmed activation at its marker; other effects await their own presentation.</summary>
        public void PresentActivation(BattleState battle,BattleSkill skill,bool enemyCaster)
        {
            if(battle==null || skill==null || _battle!=battle)return;
            if (!SkillStatusPresentation.Supports(skill))
            {
                if (skill.Effects?.ConsumesPoison == true)
                    SynchronizeFighter(battle, !enemyCaster, enemyCaster ? _player : _enemy, (int)StatusKind.Poison, !enemyCaster);
                return;
            }
            ObserveCast(skill,enemyCaster,battle,!enemyCaster);
            bool receiver=skill.Kind==SkillKind.Debuff?!enemyCaster:enemyCaster;
            // An effect that is still active after this cast (the cast was blocked) stops any replacement fade.
            for(int i=0,first=receiver?SlotsPerFighter:0;i<SlotsPerFighter;i++)
                if(_views[first+i]!=null && _views[first+i].IsReplacing && Turns(battle,receiver,i,!enemyCaster)>0)_views[first+i].CancelReplaceFade();
            SynchronizeFighter(battle,receiver,receiver?_enemy:_player,skill.Kind==SkillKind.Shield?0:(int)skill.Status,!enemyCaster);
            var revealed = Find(receiver, skill.Kind == SkillKind.Shield ? StatusKind.None : skill.Status);
            revealed?.Energy?.Restart();
            revealed?.Aura?.RestartShieldOrbit();
            if (revealed?.SourceSkillId == skill.Id) revealed.Aura?.RestartWaterBuff();
            int start=receiver?SlotsPerFighter:0,count=0,badge=0;
            for(int i=start;i<start+SlotsPerFighter;i++)if(_views[i]!=null && _views[i].HasStatus && _views[i].gameObject.activeSelf)count++;
            for(int i=start;i<start+SlotsPerFighter;i++)if(_views[i]!=null && _views[i].HasStatus && _views[i].gameObject.activeSelf)_views[i].SetBadgeLayout(badge++,count);
        }

        private void FitArtwork(SkillStatusPresentation view,Image art)
        {
            // The status marker and all active artwork use the same visible-head
            // anchor, for shield, buff and debuff on both battle participants.
            float height=_layout!=null?
                (_layout.VisualCenter(art).y-art.rectTransform.anchoredPosition.y)*2:
                art.rectTransform.rect.height;
            float visibleTop;
            if(_layout!=null && art.rectTransform.parent!=null)
            {
                Vector2 delta=_layout.VisualTop(art)-art.rectTransform.anchoredPosition;
                Vector3 worldTop=art.rectTransform.position+
                    art.rectTransform.parent.TransformVector(new Vector3(delta.x,delta.y,0f));
                visibleTop=view.rectTransform.InverseTransformPoint(worldTop).y;
            }
            else
                visibleTop=art.rectTransform.rect.height*(1f-art.rectTransform.pivot.y);
            view.SetHeadAnchor(visibleTop);
            if (view.BuffIndicators != null)
            {
                var space = view.rectTransform;
                Rect body;
                if (_layout != null) body = _layout.VisualBoundsIn(art, space);
                else
                {
                    var local = RectTransformUtility.CalculateRelativeRectTransformBounds(space, art.rectTransform);
                    body = Rect.MinMaxRect(local.min.x, local.min.y, local.max.x, local.max.y);
                }
                float left = float.NegativeInfinity, right = float.PositiveInfinity;
                float top = KeepClearTop(view, body.yMax);
                if (space.parent is RectTransform bounds && bounds.rect.width > 0f)
                {
                    left = space.InverseTransformPoint(bounds.TransformPoint(new Vector3(bounds.rect.xMin + EdgeMargin, 0f, 0f))).x;
                    right = space.InverseTransformPoint(bounds.TransformPoint(new Vector3(bounds.rect.xMax - EdgeMargin, 0f, 0f))).x;
                    top = Mathf.Min(top, space.InverseTransformPoint(bounds.TransformPoint(new Vector3(0f, bounds.rect.yMax - EdgeMargin, 0f))).y);
                }
                view.BuffIndicators.Fit(body, left, right, top);
            }
            if(view.Artwork!=null && view.BuffIndicators == null)
            {
                view.Artwork.FollowMonsterHead=true;
                // The effect's left and right limits are the status root's edges, in the view's own space.
                float minX=float.NegativeInfinity,maxX=float.PositiveInfinity;
                if(view.rectTransform.parent is RectTransform parent && parent.rect.width>0f)
                {
                    float viewX=parent.InverseTransformPoint(view.rectTransform.position).x;
                    minX=parent.rect.xMin+EdgeMargin-viewX; maxX=parent.rect.xMax-EdgeMargin-viewX;
                }
                view.Artwork.Fit(height,art==_enemy,visibleTop,_effectScale,minX,maxX,KeepClearTop(view,visibleTop));
            }
            var aura = view.Aura;
            if (aura != null && (aura.HasShieldOrbit || aura.HasWaterBuff))
            {
                var space = (RectTransform)aura.transform;
                Rect bounds;
                if (_layout != null) bounds = _layout.VisualBoundsIn(art, space);
                else
                {
                    var local = RectTransformUtility.CalculateRelativeRectTransformBounds(space, art.rectTransform);
                    bounds = Rect.MinMaxRect(local.min.x, local.min.y, local.max.x, local.max.y);
                }
                float minX = float.NegativeInfinity, maxX = float.PositiveInfinity;
                if (view.rectTransform.parent is RectTransform root && root.rect.width > 0f)
                {
                    minX = space.InverseTransformPoint(root.TransformPoint(new Vector3(root.rect.xMin + EdgeMargin, 0f, 0f))).x;
                    maxX = space.InverseTransformPoint(root.TransformPoint(new Vector3(root.rect.xMax - EdgeMargin, 0f, 0f))).x;
                }
                if (aura.HasShieldOrbit) aura.FitShieldOrbit(art, bounds, minX, maxX);
                else aura.FitWaterBuff(art, bounds, minX, maxX);
            }
            else if (aura != null)
            {
                aura.FollowMonsterHead=true;
                aura.Fit(height,art==_enemy,visibleTop,_effectScale);
            }
        }

        private static int Turns(BattleState battle, bool enemy, int slot, bool playerPhase = false)
        {
            if(playerPhase)
            {
                if((enemy?battle.EnemyHpAfterPlayerAction:battle.PlayerHpAfterPlayerAction)<=0)return 0;
                var frame=battle.StatusAfterPlayerAction(enemy);
                int remaining=Hits(battle,enemy,slot,true);
                return remaining>0?remaining:slot==0?(frame.Shield>0?frame.ShieldTurns:0):frame.Turns((StatusKind)slot);
            }
            if ((enemy ? battle.EnemyHp : battle.PlayerHp) <= 0) return 0;
            int hits=Hits(battle,enemy,slot);
            if(hits>0)return hits;
            if (slot != 0) return battle.GetStatusTurns(enemy, (StatusKind)slot);
            return (enemy ? battle.EnemyShield : battle.PlayerShield) > 0 ? (enemy ? battle.EnemyShieldTurns : battle.PlayerShieldTurns) : 0;
        }

        private static int Hits(BattleState battle, bool enemy, int slot, bool playerPhase = false) => playerPhase ?
            (slot==0?battle.StatusAfterPlayerAction(enemy).ShieldHits:battle.StatusAfterPlayerAction(enemy).Hits((StatusKind)slot)) : slot == 0 ?
            (enemy ? battle.EnemyShieldHits : battle.PlayerShieldHits) : battle.GetStatusHits(enemy, (StatusKind)slot);

        /// <summary>React at contact without revealing the already-resolved next combat snapshot early.</summary>
        public void ReactToHit(bool enemyCaster, int damage, int absorbed, bool shieldShattered = false, int reflected = 0,
            bool shieldDepleted = false)
        {
            if (damage <= 0 && absorbed <= 0 && !shieldShattered) return;
            int caster = enemyCaster ? SlotsPerFighter : 0, target = enemyCaster ? 0 : SlotsPerFighter;
            if (damage > 0 || absorbed > 0)
            {
                React(caster, StatusKind.Empower); React(caster, StatusKind.Focus); React(caster, StatusKind.Weaken);
                React(target, StatusKind.Guard); React(target, StatusKind.Sunder); React(target, StatusKind.Poison);
            }
            if (absorbed > 0 || shieldShattered)
            {
                float impactSide = _enemy != null && _player != null
                    ? Mathf.Sign(_enemy.rectTransform.position.x - _player.rectTransform.position.x) : 1f;
                var shield = _views[target];
                shield?.ReactToHit(enemyCaster ? impactSide : -impactSide, reflected > 0);
                if (shieldShattered || (shieldDepleted && shield?.Aura?.HasShieldOrbit == true))
                    Hide(target, animateExit: true);
            }
        }

        private void React(int start, StatusKind status)
        {
            var view = _views[start + (int)status];
            if (view != null && view.BuffIndicators == null) view.ReactToHit();
        }

        /// <summary>Refresh existing Buff counters from this contact's published combat frame.</summary>
        public void PresentBuffHits(BattleState battle, bool playerPhase)
        {
            if (battle == null || battle != _battle) return;
            for (int side = 0; side < 2; side++)
            for (int slot = (int)StatusKind.Empower; slot <= (int)StatusKind.Focus; slot++)
            {
                int index = side * SlotsPerFighter + slot;
                var view = _views[index];
                if (view == null || !view.gameObject.activeSelf || view.BuffIndicators == null || view.RemainingHits <= 0) continue;
                int remaining = Hits(battle, side != 0, slot, playerPhase);
                if (remaining == view.RemainingHits) continue;
                if (remaining == 0) Hide(index, animateExit: true);
                else view.SetBuffHitCount(remaining);
            }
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
                FitArtwork(view,art);
                view.Sample(time, reducedMotion, reducedFlash);
                // A fully faded, replaced effect is removed; the activation marker still performs its own cleanup.
                if (view.ReplaceFadeFinished && view.BuffIndicators == null) Hide(i);
            }
        }

        public void Clear() { for (int i = 0; i < _views.Length; i++) Hide(i); }
        private void Hide(int index, bool animateExit = false)
        {
            var view = _views[index]; if (view == null || !view.gameObject.activeSelf) return;
            if(animateExit && view.EndStatus())return;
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
