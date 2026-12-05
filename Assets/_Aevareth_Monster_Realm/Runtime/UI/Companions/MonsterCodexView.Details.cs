using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [SerializeField] private Text _monsterSkillItemCount;
        [SerializeField] private SkillLearningConfirmation _skillLearningConfirmation;
        private SkillRuneLibrary _runeLibrary;
        [SerializeField] private CanvasGroup _detailArtFade;
        [SerializeField, Min(0f)] private float _formFadeSeconds = .18f;
        private Coroutine _formMotion;
        private bool ShowsEvolution => _monsterTab == 0;
        private MonsterCodexEntry _populatedSkillsEntry;
        private int LearnSkillItemCount => _monsterSession?.Progress.GetItemCount(ItemIds.LearnSkillItem) ?? 0;

        internal bool IsShowingUnlockedSkill
        {
            get
            {
                if (!IsDetailOpen || _monsterTab != 1 || _entry == null || !_entry.Owned || _monsterSession == null ||
                    SkillLearningOpen || !string.IsNullOrEmpty(_pendingMonsterSkill) ||
                    _monsterSession.HasPendingProgressionFor(_entry.Id)) return false;
                foreach (var skill in _entry.KnownSkills)
                    if (!HasMonsterSkill(_entry.EquippedSkills, skill)) return true;
                return false;
            }
        }

        internal bool IsShowingStatPoints => IsDetailOpen && _monsterTab == 2 && _entry != null && _entry.Owned &&
            _monsterSession != null && _monsterSession.Progress.GetFreeStatPoints(_entry.Monster) > 0;
        private void ShowMonsterTab(int tab)
        {
            if(_entry==null||tab<0||tab>=_monsterTabButtons.Length||tab>0&&!_entry.CanInspect)return;
            if (_monsterTab == 0 && tab != 0)
            {
                _form = 0; _back = false;
                if (_entry.Owned) for (int i=0;i<_entry.Forms.Count;i++) if (_entry.Forms[i].Stage == _entry.CompanionStage) _form = i;
                StopFormChange();
            }
            ResetSkillLearning();
            _monsterTab=tab;
            RefreshDetail();
            if(_detailScroll!=null){_detailScroll.StopMovement();_detailScroll.verticalNormalizedPosition=1;}
        }
        private void RefreshMonsterSnapshot()
        {
            if(_monsterSession==null||_entry==null)return;
            string id=_entry.Id;_index=new MonsterCodexIndex(_catalog,_maps,_monsterSession.Progress,_monsterStarter);
            foreach(var entry in _index.Entries)if(entry.Id==id){_entry=entry;break;}
            _populatedSkillsEntry=null;RefreshDetail();
        }
        private void AllocateMonsterStat(MonsterStat stat)
        {
            if(_monsterTab!=2||_entry==null||!_entry.Owned||_monsterSession==null)return;
            if(!_monsterSession.TryAllocateStat(_entry.Id,stat,_monsterStarter,_catalog))
            {if(_monsterGrowthPoints!=null)_monsterGrowthPoints.text=_monsterSession.LastError;return;}
            RefreshMonsterSnapshot();
            AevarethUiRuntime.PlayCue("ui_confirm");
        }
        private void ChooseMonsterSkill(int index)
        {
            if (_monsterTab != 1 || _entry == null || !_entry.CanInspect || SkillLearningOpen) return;
            var progression = _entry.SkillProgression;
            if (index < 0 || index >= progression.Count) return;
            _pendingMonsterSkill = null;
            BattleSkill skill = progression[index];
            AevarethUiRuntime.PlayCue("sfx_ui_tab_switch");
            string state = "Unlocks at level " + _entry.GetSkillUnlockLevel(skill);
            bool unlocked = _entry.Owned && _monsterSession != null && HasMonsterSkill(_entry.KnownSkills, skill);
            bool unequipped = unlocked && !HasMonsterSkill(_entry.EquippedSkills, skill);
            if (unlocked)
            {
                if (!unequipped) state = "Equipped";
                else if (_monsterSession.HasPendingProgressionFor(_entry.Id)) state = "Finish this companion's progression first";
                else if (LearnSkillItemCount == 0) state = "Unequipped. Requires 1 " + SkillLearningConfirmation.ItemName;
                else
                {
                    state = "Choose a slot to learn";
                    _pendingMonsterSkill = skill.Id;
                }
            }
            if (_monsterSkillNotice != null)
                _monsterSkillNotice.text = skill.DisplayName + " \u00b7 " + state + "\n" + skill.Description + ElementMatchupText.ForSkill(skill);
            if (_monsterSkillNotice != null)
            {
                var parent = _monsterSkillNotice.transform.parent;
                _noticePassiveEffect = SkillStatIcon.BindSkill(_noticePassiveEffect, parent, skill);
                _noticeConditionEffect = SkillStatIcon.BindSkill(_noticeConditionEffect, parent, skill, conditionOnly: true);
            }
            RefreshDetail();
            if (unequipped && _detailScroll != null)
            {
                _detailScroll.StopMovement();
                _detailScroll.verticalNormalizedPosition = 1f;
                if (_pendingMonsterSkill != null)
                {
                    int slot = 0;
                    for (int i = 0; i < _entry.EquippedSkills.Count; i++)
                        if (_entry.EquippedSkills[i] == null) { slot = i; break; }
                    Select(_equippedPanels[slot].GetComponent<Button>());
                }
                else if (_monsterTabButtons.Length > 1) Select(_monsterTabButtons[1]);
            }
        }

        private static bool HasMonsterSkill(IReadOnlyList<BattleSkill> skills, BattleSkill skill)
        {
            foreach (BattleSkill candidate in skills)
                if (candidate?.Id == skill.Id) return true;
            return false;
        }

        private bool SkillLearningOpen => _skillLearningConfirmation != null && _skillLearningConfirmation.IsOpen;

        private void EquipMonsterSkill(int slot)
        {
            if (_monsterTab != 1 || _entry == null || !_entry.Owned || _monsterSession == null ||
                _skillLearningConfirmation == null || SkillLearningOpen || slot < 0 || slot >= _entry.EquippedSkills.Count) return;
            BattleSkill skill = BattleSkills.Find(_pendingMonsterSkill);
            if (skill == null) return;
            BattleSkill previous = _entry.EquippedSkills[slot];
            Button origin = _equippedPanels[slot].GetComponent<Button>();
            string monsterId = _entry.Id;
            _skillLearningConfirmation.Show(skill, previous, slot, LearnSkillItemCount,
                () => ConfirmMonsterSkill(monsterId, skill, previous?.Id, slot, origin),
                () => { ConfigureNavigation(); Select(origin); });
        }

        private void ConfirmMonsterSkill(string monsterId, BattleSkill skill, string previousId, int slot, Button origin)
        {
            if (_monsterTab != 1 || _entry?.Id != monsterId || _pendingMonsterSkill != skill.Id) return;
            bool changed = _monsterSession.TryLearnSkill(monsterId, skill.Id, slot, previousId,
                _monsterStarter, _catalog, System.Guid.NewGuid().ToString("N"));
            if (changed || LearnSkillItemCount == 0) _pendingMonsterSkill = null;
            _noticePassiveEffect?.ShowSkill(null);
            _noticeConditionEffect?.ShowSkill(null);
            if (_monsterSkillNotice != null)
                _monsterSkillNotice.text = changed ? skill.DisplayName + " equipped in slot " + (slot + 1) + "." : _monsterSession.LastError;
            RefreshMonsterSnapshot();
            Select(changed ? _monsterTabButtons[1] : origin);
            AevarethUiRuntime.PlayCue(changed ? "ui_confirm" : "ui_error");
        }

        private void ResetSkillLearning()
        {
            _pendingMonsterSkill = null;
            if (_skillLearningConfirmation != null) _skillLearningConfirmation.Dismiss();
            if (_monsterSkillNotice != null) _monsterSkillNotice.text = string.Empty;
            _noticePassiveEffect?.ShowSkill(null);
            _noticeConditionEffect?.ShowSkill(null);
        }

        private void RefreshDetail()
        {
            if(_entry==null)return;
            RefreshPartyDetail();
            bool overview=_monsterTab==0,skills=_monsterTab==1,growth=_monsterTab==2;
            if(_monsterPresentation!=null)_monsterPresentation.SetActive(true);
            if(_monsterHeroBackground!=null)
            {
                int element=(int)_entry.Monster.Element;
                _monsterHeroBackground.sprite=_entry.CanInspect&&element>=0&&element<_monsterHeroBackgrounds.Length?_monsterHeroBackgrounds[element]:_unknownHeroBackground;
                _monsterHeroBackground.enabled=_monsterHeroBackground.sprite!=null;
            }
            if(_monsterElementIcon!=null)
            {
                Sprite icon=null;
                if(_entry.CanInspect)
                    for(int i=0;i<Elements.All.Count&&i<_monsterElementIcons.Length;i++)
                        if(Elements.All[i]==_entry.Monster.Element){icon=_monsterElementIcons[i];break;}
                _monsterElementIcon.sprite=icon;
                _monsterElementIcon.gameObject.SetActive(icon!=null);
            }
            if(_monsterHpBar!=null)_monsterHpBar.gameObject.SetActive(_entry.Owned);
            RefreshDetailRecovery();
            for(int i=0;i<_monsterTabButtons.Length;i++)if(_monsterTabButtons[i]!=null)
            {
                _monsterTabButtons[i].interactable=i==0||_entry.CanInspect;
                if(i<_monsterTabIcons.Length&&_monsterTabIcons[i]!=null)_monsterTabIcons[i].color=i==_monsterTab?_monsterTabSelectedColor:_monsterTabUnselectedColor;
                if(i<_monsterTabLabels.Length&&_monsterTabLabels[i]!=null)_monsterTabLabels[i].color=i==_monsterTab?_monsterTabSelectedColor:_monsterTabUnselectedColor;
                if(i<_monsterTabIndicators.Length&&_monsterTabIndicators[i]!=null)_monsterTabIndicators[i].SetActive(i==_monsterTab);
            }
            _detailTitle.text=_entry.DisplayName;
            bool divine=_entry.Monster.Kind==MonsterKind.Divine;
            bool unseenDivine = divine && !_entry.Discovered;
            MonsterSilhouetteLayout.SetDivineSilhouette(_monsterArt, unseenDivine);
            string discovery=divine?"Divine":_entry.Discovered?"Discovered":"Undiscovered";
            _detailElement.text=_monsterPresentation!=null
                ?(_entry.Owned?"Lv. "+_entry.CompanionLevel+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element):_entry.CanInspect?Elements.DisplayName(_entry.Monster.Element)+" \u00b7 "+discovery:discovery)
                :"No. "+_entry.Number.ToString("000")+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element)+" \u00b7 "+(_entry.Owned?"Bonded \u00b7 Lv. "+_entry.CompanionLevel:discovery);
            if(_gilded&&!_entry.CanInspect)_detailElement.text="No. "+_entry.Number.ToString("000")+" \u00b7 Undiscovered";
            if (_entry.Owned && _monsterSession != null && _detailActions != null)
            {
                string membership = _monsterSession.GetActiveMonster(_monsterStarter, _catalog)?.Id == _entry.Id ? "Lead" :
                    _monsterSession.IsMonsterEquipped(_entry.Id, _monsterStarter, _catalog) ? "Equipped" : "Reserve";
                _detailElement.text = "Lv. " + _entry.CompanionLevel + " · " + membership;
            }
            else if (divine && !_entry.Owned) _detailElement.text = _entry.Discovered ? "Divine · Discovered" : "Divine · Unseen";
            for(int i=0;i<_forms.Length;i++)
            {
                bool available=ShowsEvolution&&i<_entry.Forms.Count&&(!_gilded||_entry.CanInspect);_forms[i].gameObject.SetActive(available);
                if(!available)continue;
                var label=_forms[i].GetComponentInChildren<Text>();
                var stageCard=_entry.Forms[i];
                string stageName=stageCard.Unlocked?_entry.Monster.GetFormName(stageCard.Stage):"Stage "+stageCard.Stage;
                label.text=stageName+(divine?string.Empty:"\nLv. "+stageCard.Level);
                label.color=_gilded?(i==_form?new Color(.48f,.32f,.10f):new Color(.063f,.173f,.188f)):(i==_form?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f));
                _forms[i].interactable=true;
                if(i<_monsterFormArt.Length&&_monsterFormArt[i]!=null)
                {
                    var art = _monsterFormArt[i];
                    art.sprite = stageCard.Front;
                    art.enabled = stageCard.Front != null;
                    art.color = _entry.Discovered && stageCard.Unlocked ? Color.white : Color.black;
                    MonsterSilhouetteLayout.SetDivineSilhouette(art, unseenDivine);
                }
            }
            _backArt.gameObject.SetActive(false);
            if(_overview!=null)_overview.gameObject.SetActive(false);
            if(_skillsTab!=null)_skillsTab.gameObject.SetActive(_monsterPresentation==null&&_entry.Owned);
            if(_readMore!=null)_readMore.gameObject.SetActive(false);
            if(_runes!=null)_runes.gameObject.SetActive((_monsterPresentation==null||divine)&&_entry.CanInspect);
            if(_equippedRoot!=null)_equippedRoot.gameObject.SetActive(_entry.Owned&&(_monsterPresentation==null?!growth:skills));
            if(_equippedLabel!=null)_equippedLabel.gameObject.SetActive(_entry.CanInspect&&(_monsterPresentation==null?!growth:skills));
            if (_monsterSkillItemCount != null)
            {
                _monsterSkillItemCount.gameObject.SetActive(_entry.Owned && skills);
                _monsterSkillItemCount.text = SkillLearningConfirmation.ItemName + " \u00d7 " + LearnSkillItemCount +
                    " \u00b7 1 per skill change";
            }
            if(_formLabel!=null)_formLabel.gameObject.SetActive(_entry.CanInspect&&ShowsEvolution);
            if(_stats!=null)_stats.gameObject.SetActive(_entry.CanInspect&&overview&&_monsterPresentation==null);
            if(_detailBody!=null)_detailBody.gameObject.SetActive(overview);
            if(_monsterFieldNotesPanel!=null)_monsterFieldNotesPanel.gameObject.SetActive(overview);
            if(_familyStory!=null)_familyStory.text=_entry.CanInspect?_entry.Monster.FamilyDescription:string.Empty;
            if(_familyStoryPanel!=null)_familyStoryPanel.gameObject.SetActive(overview&&_entry.CanInspect&&_familyStory!=null&&!string.IsNullOrWhiteSpace(_familyStory.text));
            if(_familyStoryPanel!=null&&_entry.CanInspect)
            {
                int element=(int)_entry.Monster.Element;var face=_familyStoryPanel.GetComponent<Image>();
                if(face!=null&&element>=0&&element<_familyStorySkins.Length&&_familyStorySkins[element]!=null)face.sprite=_familyStorySkins[element];
            }
            UpdateOverviewArt(_familyStoryArt,_entry.CanInspect&&_monsterHeroBackground!=null?_monsterHeroBackground.sprite:null);
            if(_monsterHabitatPanel!=null)_monsterHabitatPanel.gameObject.SetActive(false);
            if(_monsterHabitat!=null)_monsterHabitat.text=string.Empty;
            UpdateOverviewArt(_monsterHabitatArt,_entry.CanInspect&&_monsterHeroBackground!=null?_monsterHeroBackground.sprite:null);
            if(_detailScroll!=null)_detailScroll.gameObject.SetActive(!growth);
            if(_monsterGrowth!=null)_monsterGrowth.gameObject.SetActive(growth&&_entry.CanInspect);
            if(_monsterElementMatchups!=null)
            {
                _monsterElementMatchups.gameObject.SetActive(growth&&_entry.CanInspect);
                _monsterElementMatchups.text=_entry.CanInspect?ElementMatchupText.ForElement(_entry.Monster.Element):string.Empty;
            }
            if(_skillLibraryLabel==null)_skillLibraryLabel=(_detail.transform.Find("CodexSkillLibraryLabel")??_detailScroll?.content.Find("CodexSkillLibraryLabel"))?.GetComponent<Text>();
            if(_skillLibraryLabel!=null){_skillLibraryLabel.gameObject.SetActive(_entry.CanInspect);_skillLibraryLabel.text="Skill library \u00b7 "+_entry.SkillProgression.Count;}
            if(_skillLibraryLabel!=null)_skillLibraryLabel.gameObject.SetActive(_entry.CanInspect&&skills);
            foreach(var panel in SkillPanels)if(panel!=null)panel.gameObject.SetActive(_entry.CanInspect&&skills&&panel.Skill!=null);
            if(_skillFilterRoot!=null)_skillFilterRoot.gameObject.SetActive(false);
            if(_skillFilterEmpty!=null)_skillFilterEmpty.gameObject.SetActive(false);
            if(_monsterSkillNotice!=null)_monsterSkillNotice.gameObject.SetActive(_entry.CanInspect&&skills&&!string.IsNullOrEmpty(_monsterSkillNotice.text));
            if(_statsGrid!=null)_statsGrid.gameObject.SetActive(_entry.CanInspect&&overview);
            foreach(var panel in _equippedPanels)if(panel!=null){panel.gameObject.SetActive(_entry.Owned&&(_monsterPresentation==null?!growth:skills));var button=panel.GetComponent<Button>();if(button!=null)button.interactable=skills&&!string.IsNullOrEmpty(_pendingMonsterSkill);}
            if(!_entry.CanInspect)
            {
                Art(_monsterArt,_entry.Monster.GetFrontForStage(_entry.CompanionStage),Vector2.zero,Vector2.one);_monsterArt.color=Color.black;
                _formLabel.text="An unwritten chapter";
                _detailBody.text="Encounter this monster to reveal its field notes.";
                if(_stats!=null)_stats.text="Stats and skills unknown";
                LayoutDetails(_frame.rect.size);ConfigureNavigation();return;
            }
            var form=_entry.Forms[Mathf.Clamp(_form,0,_entry.Forms.Count-1)];
            if(form.Unlocked)_detailTitle.text=_entry.Monster.GetFormName(form.Stage);
            bool hasBack=form.Unlocked&&form.Back!=null&&form.Front!=null&&form.Back!=form.Front;
            if(!hasBack)_back=false;
            _backArt.gameObject.SetActive(hasBack);
            Art(_monsterArt,_back?form.Back:form.Front,Vector2.zero,Vector2.one);
            _monsterArt.color=_entry.Discovered&&form.Unlocked?Color.white:Color.black;
            if(_runes!=null)_runes.SetFrame(_entry.Monster.Element,0,true,true);
            if(_backArt!=null)
            {
                var backLabel=_backArt.GetComponentInChildren<Text>(true);
                if(backLabel!=null)backLabel.text=_back?"View front":"View back";
            }
            if (ShowsEvolution)
            {
                _formLabel.text = "Stage " + form.Stage + (_entry.Owned && form.Stage == _entry.CompanionStage ? " · Current form" :
                    form.Unlocked ? " · Preview" : " · Unlocks at Lv. " + form.Level);
                if (!form.Unlocked) _detailTitle.text = "Unknown form";
                var familyBonus = _entry.Monster.GetFamilyEvolutionBonus(form.Stage);
                if (familyBonus.HpPercent > 0) _formLabel.text += " ? +" + familyBonus.HpPercent + "% base max HP";
                if (familyBonus.DefencePercent > 0) _formLabel.text += " ? +" + familyBonus.DefencePercent + "% base defence";
                if (familyBonus.CriticalPoints > 0) _formLabel.text += " ? +" + familyBonus.CriticalPoints + " pts critical chance";
            }
            bool showHabitat=overview&&form.Unlocked&&_monsterHabitatPanel!=null&&_monsterHabitat!=null&&!string.IsNullOrEmpty(_entry.HabitatSummary);
            if(_monsterHabitat!=null)_monsterHabitat.text=showHabitat?_entry.HabitatSummary:string.Empty;
            if(_monsterHabitatPanel!=null)_monsterHabitatPanel.gameObject.SetActive(showHabitat);
            _detailBody.text=!form.Unlocked?"Reach Lv. "+form.Level+" with this companion to reveal this evolution.":PassiveRules.Description(_entry.Monster.Passive)+
                (showHabitat||string.IsNullOrEmpty(_entry.HabitatSummary)?string.Empty:"\nHabitat: "+_entry.HabitatSummary+".");
            _detailBody.text+="\n\n"+ElementMatchupText.ForElement(_entry.Monster.Element);
            bool currentForm = _entry.Owned && form.Stage == _entry.CompanionStage;
            MonsterStats stats = currentForm ? _entry.CompanionStats : MonsterStats.For(_entry.Monster, form.Level, stage: form.Stage);
            if(_stats!=null&&!_entry.Owned)_stats.text="REFERENCE \u00b7 Lv. "+form.Level+" \u00b7 Untrained";
            ShowStatGrid(stats);
            if(_statsGrid!=null)_statsGrid.gameObject.SetActive(overview);
            if(_monsterGrowthPoints!=null)_monsterGrowthPoints.text=_entry.Owned&&_monsterSession!=null?_monsterSession.Progress.GetFreeStatPoints(_entry.Monster)+(_monsterCompactGrowthPoints?string.Empty:" points available"):"Bond to train";
            if (_entry.Owned) stats = _entry.CompanionStats;
            string[] values={stats.Offence.ToString(),stats.Defence.ToString(),stats.MaxHp.ToString(),(stats.CriticalChance*100f).ToString("0.#")+"%"};
            int free=_entry.Owned&&_monsterSession!=null?_monsterSession.Progress.GetFreeStatPoints(_entry.Monster):0;
            if (growth && free > 0)
            {
                var allocation = _monsterSession.Progress.GetAllocation(_entry.Monster.Id);
                var balance = GameBalance.Current;
                int extra = balance.SpecializationDefenceBonus(allocation.Defence + 1) - balance.SpecializationDefenceBonus(allocation.Defence);
                if (extra > 0) values[(int)MonsterStat.Defence] += " · +" + (1 + extra);
                float extraCritical = balance.SpecializationCriticalBonus(allocation.Critical + 1) -
                    balance.SpecializationCriticalBonus(allocation.Critical);
                if (extraCritical > 0 && stats.CriticalChance < .5f)
                {
                    allocation.Critical++;
                    float gain = MonsterStats.For(_entry.Monster, _entry.CompanionLevel, allocation,
                        _entry.CompanionStage).CriticalChance - stats.CriticalChance;
                    values[(int)MonsterStat.Critical] += " · +" + (gain * 100f).ToString("0.##") + "%";
                }
            }
            for(int i=0;i<_monsterGrowthValues.Length&&i<values.Length;i++)if(_monsterGrowthValues[i]!=null)_monsterGrowthValues[i].text=values[i];
            for(int i=0;i<_monsterGrowthButtons.Length;i++)if(_monsterGrowthButtons[i]!=null)_monsterGrowthButtons[i].interactable=_entry.Owned&&free>0&&(i!=(int)MonsterStat.Critical||stats.CriticalChance<.5f);
            int equippedCount=0;foreach(var skill in _entry.EquippedSkills)if(skill!=null)equippedCount++;
            if(_equippedLabel!=null)_equippedLabel.text=_entry.Owned?"Equipped skills \u00b7 "+equippedCount+" / "+_equippedPanels.Length:"Not bonded \u00b7 No equipped skills";
            // Entries are immutable read-only snapshots, including learned skills,
            // equipped slots and finite uses. Form/back previews change none of them.
            if(!ReferenceEquals(_populatedSkillsEntry,_entry))PopulateDetailSkills();
            foreach(var panel in SkillPanels)if(panel!=null)panel.gameObject.SetActive(skills&&panel.Skill!=null);
            LayoutDetails(_frame.rect.size);ConfigureNavigation();
        }
        private static void UpdateOverviewArt(Image image,Sprite sprite)
        {
            if(image==null)return;
            image.sprite=sprite;
            var fitter=image.GetComponent<AspectRatioFitter>();
            if(fitter!=null&&sprite!=null&&sprite.rect.height>0f)fitter.aspectRatio=sprite.rect.width/sprite.rect.height;
        }
        private void RefreshDetailRecovery()
        {
            if (_entry == null) return;
            if (_recoverySkills != null) _recoverySkills.text = _entry.Owned && _monsterSession != null
                ? FarmRecoverySummary.UsesLabel(_monsterSession.Progress, _entry.Monster) : string.Empty;
            if (_recoveryTime != null)
            {
                bool recovering = _entry.Owned && _monsterSession != null && _monsterSession.IsMonsterSleeping(_entry.Monster);
                _recoveryTime.text = recovering ? "Recovering · " + System.TimeSpan.FromSeconds(System.Math.Ceiling(
                    _monsterSession.RecoverySecondsRemaining(_entry.Monster))).ToString(@"m\:ss") : string.Empty;
            }
            int hp = 0;
            int maximum = 1;
            if (_entry.Owned)
            {
                var progress = _monsterSession?.Progress;
                hp = progress?.GetMonsterHp(_entry.Monster) ?? _entry.CompanionHp;
                maximum = progress != null ? progress.GetMonsterStats(_entry.Monster).MaxHp : _entry.CompanionStats.MaxHp;
                if (_stats != null)
                {
                    bool sleeping = _monsterSession != null && _monsterSession.IsMonsterSleeping(_entry.Monster);
                    _stats.text = "CURRENT \u00b7 Lv. " + _entry.CompanionLevel + (sleeping ? " \u00b7 Sleeping / recovering" : string.Empty);
                }
            }
            if (_monsterHpValue != null)
            {
                _monsterHpValue.text = _entry.Owned ? hp + " / " + maximum : string.Empty;
            }
            if (_monsterHpFill != null) _monsterHpFill.anchorMax = new Vector2(Mathf.Clamp01((float)hp / maximum), 1f);
            if (_entry.Owned && _statValues.Length > 0 && _statValues[0] != null) _statValues[0].text = hp + " / " + maximum;
        }

        private void PlayFormChange()
        {
            if (_entry == null || !_entry.CanInspect) return;
            AevarethUiRuntime.PlayCue("sfx_ui_page_turn");
            StopFormChange();
            if (Application.isPlaying && isActiveAndEnabled && _detailArtFade != null && _formFadeSeconds > 0f && !AevarethUiPreferences.ReducedMotion)
                _formMotion = StartCoroutine(FadeForm());
        }

        private System.Collections.IEnumerator FadeForm()
        {
            for (float elapsed = 0f; elapsed < _formFadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                _detailArtFade.alpha = Mathf.Lerp(.45f, 1f, AevarethMotion.EaseOutCubic(elapsed / _formFadeSeconds));
                yield return null;
            }
            _detailArtFade.alpha = 1f;
            _formMotion = null;
        }

        private void StopFormChange()
        {
            if (_formMotion != null) StopCoroutine(_formMotion);
            _formMotion = null;
            if (_detailArtFade != null) _detailArtFade.alpha = 1f;
        }

        private int DetailSkillUses(BattleSkill skill) => skill == null ? -1 :
            _entry.Owned && _monsterSession != null ? _monsterSession.Progress.GetSkillUses(_entry.Id, skill) : _entry.GetSkillUses(skill);

        private SkillCardPanel[] SkillPanelsFor(int count)
        {
            var panels = SkillPanels;
            if (count <= panels.Length || _skillPanels.Length == 0) return panels;
            // Extend the saved library using the same authored card and parent.
            var template = _skillPanels[_skillPanels.Length - 1];
            if (template == null) return panels;
            int firstExtra = panels.Length;
            System.Array.Resize(ref panels, count);
            for (int i = firstExtra; i < panels.Length; i++)
            {
                var card = Instantiate(template, template.transform.parent, false);
                card.name = "CodexSkill_" + (i + 1);
                card.gameObject.SetActive(false);
                panels[i] = card;
                if (isActiveAndEnabled) BindSkillPanel(card, i);
            }
            return _expandedSkillPanels = panels;
        }

        private void PopulateDetailSkills()
        {
            var known=new HashSet<string>();foreach(var skill in _entry.KnownSkills)known.Add(skill.Id);
            var equipped=new HashSet<string>();foreach(var skill in _entry.EquippedSkills)if(skill!=null)equipped.Add(skill.Id);
            if(_runeLibrary==null)_runeLibrary=Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            for(int i=0;i<_equippedPanels.Length;i++)
            {
                if(!_entry.Owned)continue;
                BattleSkill skill=i<_entry.EquippedSkills.Count?_entry.EquippedSkills[i]:null;
                _equippedPanels[i].SetCornerRoleVisible(true);
                _equippedPanels[i].SetLibraryLockVisible(false);
                _equippedPanels[i].Show(skill,Rune(skill),DetailSkillUses(skill),string.Empty,false,true);
            }
            var progression=_entry.SkillProgression;
            var panels = SkillPanelsFor(progression.Count);
            for(int i=0;i<panels.Length;i++)
            {
                var panel = panels[i];
                if(panel==null)continue;
                if(i>=progression.Count){panel.Show(null,null,0,string.Empty,false,true);panel.gameObject.SetActive(false);continue;}
                BattleSkill skill=progression[i];bool unlocked=known.Contains(skill.Id),isEquipped=equipped.Contains(skill.Id);
                string state=isEquipped?"Equipped":unlocked?"Unlocked \u00b7 Unequipped":
                    "Locked \u00b7 Level "+_entry.GetSkillUnlockLevel(skill);
                panel.SetCornerRoleVisible(false);
                panel.SetLibraryLockVisible(true);
                panel.Show(skill,Rune(skill),unlocked?DetailSkillUses(skill):-1,state,!unlocked,true,
                    preserveStateWhenDepleted:true);
            }
            _populatedSkillsEntry=_entry;
        }
        private void ShowStatGrid(MonsterStats stats)
        {
            if(_statsGrid==null&&!Application.isPlaying)AuthorStats();
            if(_statsGrid==null)return;
            _statsGrid.gameObject.SetActive(true);
            if (!_entry.Owned) _statValues[0].text=stats.MaxHp.ToString();
            _statValues[1].text=stats.Offence.ToString();_statValues[2].text=stats.Defence.ToString();
            _statValues[3].text=(stats.CriticalChance*100f).ToString("0.#")+"%";
        }
        public void AuthorStats()
        {
            if(Application.isPlaying)return;
#if UNITY_EDITOR
            if(_statsGrid==null)
            {
                var parent=_detailScroll!=null?_detailScroll.content:(RectTransform)_detail.transform;
                _statsGrid=CommerceUi.Rect("Codex Stats Grid",parent);var theme=CommerceUiTheme.Load();
                string[] names={"HP","Offence","Defence","Critical"};
                for(int i=0;i<4;i++)
                {
                    float left=(i%2)*.54f,bottom=i<2?.5f:0;
                    var label=CommerceUi.Text("Stat "+names[i],_statsGrid,names[i],theme,left,bottom,left+.20f,bottom+.5f,32);
                    label.alignment=TextAnchor.MiddleLeft;
                    _statValues[i]=CommerceUi.Text("Stat "+names[i]+" Value",_statsGrid,"",theme,left+.21f,bottom,left+.45f,bottom+.5f,34,true);
                    _statValues[i].alignment=TextAnchor.MiddleRight;
                }
            }
#endif
        }
        private Sprite Rune(BattleSkill skill)=>SkillArtworkView.Resolve(skill);
    }
}
