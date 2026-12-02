using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Title New Game / Load Game and Settings export/import on the real saved scenes, in scoped test storage.</summary>
    public sealed partial class StartupFlowTests
    {
        private const string HomeScenePath="Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string WorldJson="{\"version\":14,\"currentMapId\":\"verdant-reach\",\"coins\":42}";

        private sealed class FakeDialog:ISaveFileDialog
        {
            public string ImportPath;public PickerStatus ImportStatus=PickerStatus.Completed;
            public string ExportDestination;public PickerStatus ExportStatus=PickerStatus.Completed;public string ExportedSource;public int Opens;
            public void PickImport(Action<PickerResult> done){Opens++;done(ImportStatus==PickerStatus.Completed?new PickerResult(PickerStatus.Completed,ImportPath):new PickerResult(ImportStatus));}
            public void PickExport(string source,string name,Action<PickerResult> done)
            {
                Opens++;ExportedSource=source;
                if(ExportStatus!=PickerStatus.Completed){done(new PickerResult(ExportStatus,null,"nope"));return;}
                File.Copy(source,ExportDestination,true);done(new PickerResult(PickerStatus.Completed,ExportDestination));
            }
        }

        private string[] _backupBaseline=new string[0];
        private string[] CreatedBackups()=>PortableJourneySaves.ListBackups(SaveLocation.Default).Except(_backupBaseline).ToArray();
        private IEnumerator BaselineBackups(){_backupBaseline=PortableJourneySaves.ListBackups(SaveLocation.Default);yield break;}
        private static void SeedLiveSave(string name="Aelia",string world=WorldJson)
        {
            Directory.CreateDirectory(JourneySavePaths.DirectoryPath);
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wayfarer","aquafin",name,21,JourneyOnboardingStage.Complete,JourneyProfile.TutorialPageCount));
            if(world!=null)File.WriteAllText(WorldPath,world);
        }
        private static OnboardingScreen Title=>Object.FindAnyObjectByType<OnboardingScreen>();
        private static string[] LiveDocuments()=>new[]{File.Exists(ProfilePath)?File.ReadAllText(ProfilePath):null,File.Exists(WorldPath)?File.ReadAllText(WorldPath):null};
        private static string TempFile(string name)=>Path.Combine(Application.temporaryCachePath,"save-flow-"+Guid.NewGuid().ToString("N")+"-"+name);
        private static Button DialogButton(SaveDialog dialog,string objectName)=>dialog.GetComponentsInChildren<Button>(true).Single(b=>b.name==objectName);

        private static Rect ScreenRect(Button button)
        {
            var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);
            var camera=button.GetComponentInParent<Canvas>().worldCamera;
            var min=RectTransformUtility.WorldToScreenPoint(camera,corners[0]);var max=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        [UnityTest] public IEnumerator FirstLaunchOffersBalancedNewGameAndLoadGameWithoutCreatingASave()
        {
            yield return LaunchRaw();
            Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene));
            var screen=Title;Assert.That(screen.NewGameButton.GetComponentInChildren<Text>().text,Is.EqualTo("New Game"));
            Assert.That(screen.LoadGameButton.GetComponentInChildren<Text>().text,Is.EqualTo("Load Game"));
            Canvas.ForceUpdateCanvases();yield return null;
            Rect a=ScreenRect(screen.NewGameButton),b=ScreenRect(screen.LoadGameButton);
            Assert.That(a.Overlaps(b),Is.False,"The two title buttons must not overlap.");
            Assert.That(a.width,Is.EqualTo(b.width).Within(1f));Assert.That(a.height,Is.EqualTo(b.height).Within(1f));
            Assert.That(a.height,Is.GreaterThanOrEqualTo(Screen.height*.04f),"Buttons stay touch-friendly.");
            Assert.That(a.xMin,Is.GreaterThanOrEqualTo(0));Assert.That(a.xMax,Is.LessThanOrEqualTo(Screen.width));Assert.That(b.xMax,Is.LessThanOrEqualTo(Screen.width));
            Assert.That(screen.Dialog.IsOpen,Is.False);
            Assert.That(File.Exists(ProfilePath)||File.Exists(WorldPath),Is.False,"Opening the title creates nothing.");
        }

        [UnityTest] public IEnumerator NewGameWithoutASaveGoesStraightToCharacterCreation()
        {
            yield return LaunchRaw();yield return Click(Title.NewGameButton);
            Assert.That(Title.Dialog.IsOpen,Is.False,"No confirmation is needed when nothing would be replaced.");
            yield return WaitScene(JourneyStartup.CharacterScene);
            Assert.That(CreatedBackups(),Is.Empty);
        }

        [UnityTest] public IEnumerator NewGameWithProgressAsksFirstAndCancelKeepsEverything()
        {
            SeedLiveSave();string[] before=LiveDocuments();
            yield return LaunchRaw();yield return Click(Title.NewGameButton);
            var dialog=Title.Dialog;Assert.That(dialog.IsOpen,Is.True);Assert.That(dialog.TitleText,Does.Contain("New Adventure"));
            Assert.That(LiveDocuments(),Is.EqualTo(before),"Nothing changes before confirmation.");
            yield return Click(dialog.CancelButton);
            Assert.That(dialog.IsOpen,Is.False);Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene));
            Assert.That(LiveDocuments(),Is.EqualTo(before));Assert.That(CreatedBackups(),Is.Empty);
        }

        [UnityTest] public IEnumerator ConfirmedNewGameBacksUpTheOldJourneyThenStartsCharacterCreation()
        {
            SeedLiveSave();string[] before=LiveDocuments();
            yield return LaunchRaw();yield return Click(Title.NewGameButton);yield return Click(Title.Dialog.PrimaryButton);
            yield return WaitScene(JourneyStartup.CharacterScene);
            Assert.That(File.Exists(ProfilePath),Is.False,"The new journey starts with no saved progress.");
            var backups=CreatedBackups();Assert.That(backups,Has.Length.EqualTo(1));
            Assert.That(File.ReadAllText(Path.Combine(SaveLocation.Default.BackupRoot,backups[0],"journey-profile.json")),Is.EqualTo(before[0]));
            Assert.That(File.ReadAllText(Path.Combine(SaveLocation.Default.BackupRoot,backups[0],"world-progress.json")),Is.EqualTo(before[1]));
            Assert.That(AppRoot.Instance.SavedProfile.HasCharacter,Is.False,"The running session was reinitialised.");
        }

        [UnityTest] public IEnumerator LoadGameWithoutAnAutosaveDisablesContinueButAllowsFileImport()
        {
            yield return LaunchRaw();yield return Click(Title.LoadGameButton);
            var dialog=Title.Dialog;Assert.That(dialog.IsOpen,Is.True);
            Assert.That(dialog.PrimaryButton.interactable,Is.False,"Continue Autosave is disabled without a save.");
            Assert.That(dialog.PrimaryButton.GetComponentInChildren<Text>().text,Is.EqualTo("Continue Autosave"));
            Assert.That(dialog.SecondaryButton.interactable,Is.True);Assert.That(dialog.SecondaryButton.GetComponentInChildren<Text>().text,Is.EqualTo("Load Save File"));
            Assert.That(dialog.BodyText,Does.Contain("No autosave"));
            yield return Click(dialog.CancelButton);Assert.That(dialog.IsOpen,Is.False);Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene));
        }

        [UnityTest] public IEnumerator ContinueAutosaveShowsTheSavedAdventurerAndOpensTheSavedCheckpoint()
        {
            SeedLiveSave("Mira");yield return LaunchRaw();yield return Click(Title.LoadGameButton);
            Assert.That(Title.Dialog.PrimaryButton.interactable,Is.True);Assert.That(Title.Dialog.BodyText,Does.Contain("Mira"));Assert.That(Title.Dialog.BodyText,Does.Contain("Verdant Reach"));
            yield return Click(Title.Dialog.PrimaryButton);yield return WaitScene(HomeScenePath);
            Assert.That(AppRoot.Instance.SavedProfile.CharacterName,Is.EqualTo("Mira"));Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(42));
        }

        [UnityTest] public IEnumerator ContinueAutosaveKeepsReadableProgressAfterRejectedActionsAndFailedWrites()
        {
            SeedLiveSave();
            yield return LaunchRaw();
            var world = AppRoot.Instance.World;
            var location = SaveLocation.Default;
            Assert.That(world.ResolveEncounter(false, false), Is.False);
            Assert.That(PortableJourneySaves.GetAutosaveStatus(location).Healthy, Is.True, world.LastError);

            string[] before = LiveDocuments();
            string obstruction = WorldPath + ".backup-autosave-1";
            Directory.CreateDirectory(obstruction);
            try { Assert.That(world.Save(), Is.False, "A directory at the backup path must reject the save."); }
            finally { Directory.Delete(obstruction); }
            Assert.That(LiveDocuments(), Is.EqualTo(before));
            Assert.That(world.ResolveEncounter(false, false), Is.False);
            Assert.That(PortableJourneySaves.GetAutosaveStatus(location).Healthy, Is.False, "A rejected action must not clear a real write failure.");

            yield return Click(Title.LoadGameButton);
            Assert.That(Title.Dialog.BodyText, Does.Contain("latest autosave failed"));
            yield return Click(Title.Dialog.PrimaryButton);
            yield return WaitScene(HomeScenePath);
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(42));
            Assert.That(AppRoot.Instance.World.Save(), Is.True, AppRoot.Instance.World.LastError);
            Assert.That(PortableJourneySaves.GetAutosaveStatus(location).Healthy, Is.True);
        }

        [UnityTest] public IEnumerator LoadSaveFileRestoresAnotherInstallationsProgressAfterConfirmation()
        {
            SeedLiveSave("Traveller","{\"version\":14,\"currentMapId\":\"verdant-reach\",\"coins\":777}");
            string package=TempFile("other.aevsave");Assert.That(PortableJourneySaves.Export(SaveLocation.Default,package).Success,Is.True);
            string[] exported=LiveDocuments();
            SeedLiveSave("Current","{\"version\":14,\"currentMapId\":\"verdant-reach\",\"coins\":1}");
            var fake=new FakeDialog{ImportPath=package};SaveFilePicker.Dialog=fake;
            try
            {
                yield return LaunchRaw();yield return Click(Title.LoadGameButton);yield return Click(Title.Dialog.SecondaryButton);
                var dialog=Title.Dialog;Assert.That(dialog.IsOpen,Is.True);
                Assert.That(dialog.BodyText,Does.Contain("Traveller"));Assert.That(dialog.BodyText,Does.Contain("Verdant Reach"));Assert.That(dialog.BodyText,Does.Contain("Exported"));
                Assert.That(File.ReadAllText(ProfilePath),Does.Contain("Current"),"No replacement before confirmation.");
                yield return Click(dialog.PrimaryButton);yield return WaitScene(HomeScenePath);
                Assert.That(LiveDocuments()[0],Is.EqualTo(exported[0]));Assert.That(AppRoot.Instance.SavedProfile.CharacterName,Is.EqualTo("Traveller"));Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(777));
                Assert.That(CreatedBackups(),Has.Length.EqualTo(1));
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(package);}
        }

        [UnityTest] public IEnumerator CancelingTheImportConfirmationOrTheFilePickerKeepsProgress()
        {
            SeedLiveSave("Traveller");string package=TempFile("other.aevsave");Assert.That(PortableJourneySaves.Export(SaveLocation.Default,package).Success,Is.True);
            SeedLiveSave("Current");string[] before=LiveDocuments();
            var fake=new FakeDialog{ImportPath=package};SaveFilePicker.Dialog=fake;
            try
            {
                yield return LaunchRaw();yield return Click(Title.LoadGameButton);yield return Click(Title.Dialog.SecondaryButton);
                yield return Click(Title.Dialog.CancelButton); // cancels the replacement confirmation
                Assert.That(LiveDocuments(),Is.EqualTo(before));Assert.That(Title.Dialog.TitleText,Is.EqualTo("Load Game"),"Returns to the Load Game choices.");
                fake.ImportStatus=PickerStatus.Canceled;yield return Click(Title.Dialog.SecondaryButton);
                Assert.That(LiveDocuments(),Is.EqualTo(before));Assert.That(Title.Dialog.TitleText,Is.EqualTo("Load Game"));
                Assert.That(CreatedBackups(),Is.Empty);
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(package);}
        }

        [UnityTest] public IEnumerator CorruptOrIncompatibleFilesShowAClearErrorAndPreserveProgress()
        {
            SeedLiveSave("Current");string[] before=LiveDocuments();
            string bad=TempFile("bad.aevsave");File.WriteAllText(bad,"{\"format\":1,\"testSession\":"+(SaveLocation.Default.IsTestSession?"true":"false")+",\"profile\":\"AAAA\",\"digest\":\"deadbeef\"}");
            string future=TempFile("future.aevsave");File.WriteAllText(future,"{\"format\":99,\"profile\":\"AAAA\",\"digest\":\"x\"}");
            var fake=new FakeDialog{ImportPath=bad};SaveFilePicker.Dialog=fake;
            try
            {
                yield return LaunchRaw();yield return Click(Title.LoadGameButton);yield return Click(Title.Dialog.SecondaryButton);
                Assert.That(Title.Dialog.TitleText,Is.EqualTo("Save Could Not Be Loaded"));Assert.That(Title.Dialog.BodyText,Does.Contain("damaged").Or.Contain("integrity"));
                Assert.That(Title.Dialog.BodyText,Does.Not.Contain(Path.GetTempPath()));
                fake.ImportPath=future;yield return Click(Title.Dialog.PrimaryButton); // Choose Another File
                Assert.That(Title.Dialog.BodyText,Does.Contain("newer version"));
                Assert.That(LiveDocuments(),Is.EqualTo(before));Assert.That(SceneManager.GetActiveScene().path,Is.EqualTo(JourneyStartup.TitleScene));
                Assert.That(CreatedBackups(),Is.Empty);
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(bad);File.Delete(future);}
        }

        [UnityTest] public IEnumerator EscapeDismissesTheOpenDialogThroughTheInputSystem()
        {
            SeedLiveSave();yield return LaunchRaw();yield return Click(Title.NewGameButton);Assert.That(Title.Dialog.IsOpen,Is.True);
            yield return Press(UnityEngine.InputSystem.Key.Escape);yield return null;
            Assert.That(Title.Dialog.IsOpen,Is.False);
        }

        // ---- Settings ----------------------------------------------------------------------------------
        private IEnumerator OpenSettings()
        {
            SeedLiveSave();yield return LoadSceneReady(HomeScenePath);
            var host=Object.FindAnyObjectByType<CommerceHost>();host.OpenSettings();yield return null;
        }
        private static SaveDataSection Section=>Object.FindObjectsByType<SaveDataSection>(FindObjectsInactive.Include).Single();

        [UnityTest] public IEnumerator SettingsShowsAutosaveStatusAndExportImportWithoutAManualSaveButton()
        {
            yield return OpenSettings();var section=Section;
            Assert.That(section.IsAuthored,Is.True,"The Save Data block is authored in the saved prefab.");
            Assert.That(section.StatusLabel.text,Does.StartWith("Autosave on"));Assert.That(section.ExportButton.interactable,Is.True);
            var names=Object.FindObjectsByType<Button>(FindObjectsInactive.Include).Where(b=>b.transform.IsChildOf(section.transform.parent.parent)).Select(b=>b.GetComponentInChildren<Text>(true)?.text).ToArray();
            Assert.That(names,Has.None.EqualTo("Save"));Assert.That(names,Has.None.EqualTo("Save Game"));
            Assert.That(names,Does.Contain("How to Play"));Assert.That(names,Does.Contain("Title Screen"),"Existing Settings actions are preserved.");
        }

        [UnityTest] public IEnumerator SettingsExportWritesAValidPortablePackageAndLeavesNoTemporaryCopy()
        {
            yield return OpenSettings();var section=Section;string destination=TempFile("exported.aevsave");string[] before=LiveDocuments();
            var fake=new FakeDialog{ExportDestination=destination};SaveFilePicker.Dialog=fake;
            try
            {
                yield return Click(section.ExportButton);
                Assert.That(section.FeedbackLabel.text,Is.EqualTo("Save exported."));
                Assert.That(PortableJourneySaves.ReadPreview(SaveLocation.Default,destination).Preview.CharacterName,Is.EqualTo("Aelia"));
                Assert.That(File.Exists(fake.ExportedSource),Is.False,"The private cache copy is removed after the transfer.");
                Assert.That(LiveDocuments(),Is.EqualTo(before),"Exporting never changes progress.");
                fake.ExportStatus=PickerStatus.Canceled;yield return Click(section.ExportButton);Assert.That(section.FeedbackLabel.text,Is.EqualTo("Export canceled."));
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(destination);}
        }

        [UnityTest] public IEnumerator SettingsBlocksExportDuringRecoveryAndAllowsCommittedCleanup()
        {
            yield return OpenSettings();
            var section=Section;
            string directory=TempFile("export-recovery");
            var where=new SaveLocation(directory,true);
            Directory.CreateDirectory(directory);
            File.Copy(ProfilePath,where.ProfilePath);File.Copy(WorldPath,where.WorldPath);
            string[] before={File.ReadAllText(where.ProfilePath),File.ReadAllText(where.WorldPath)};
            var fake=new FakeDialog{ExportDestination=Path.Combine(directory,"export.aevsave")};
            SaveFilePicker.Dialog=fake;section.Location=where;
            try
            {
                section.Refresh();Assert.That(section.ExportButton.interactable,Is.True);
                Directory.CreateDirectory(where.BackupRoot);
                string prepared="{\"format\":1,\"backup\":\"retained\",\"expectedDigest\":\""+new string('0',64)+"\",\"committed\":false}";
                File.WriteAllText(where.JournalPath,prepared);
                // The button was enabled before recovery became pending; the action must check again.
                section.ExportButton.onClick.Invoke();yield return null;
                Assert.That(fake.Opens,Is.Zero,"An unresolved journey must not open the export picker.");
                Assert.That(File.Exists(fake.ExportDestination),Is.False);
                Assert.That(section.ExportButton.interactable,Is.False);
                Assert.That(section.StatusLabel.text,Does.StartWith("Autosave paused"));
                Assert.That(section.FeedbackLabel.text,Does.Contain("needs recovery"));
                section.Refresh();Assert.That(section.ExportButton.interactable,Is.False);

                string committed=prepared.Replace("\"committed\":false","\"committed\":true");
                File.WriteAllText(where.JournalPath,committed);
                section.Refresh();Assert.That(section.ExportButton.interactable,Is.True);
                yield return Click(section.ExportButton);
                Assert.That(fake.Opens,Is.EqualTo(1));
                Assert.That(section.FeedbackLabel.text,Is.EqualTo("Save exported."));
                Assert.That(PortableJourneySaves.ReadPreview(where,fake.ExportDestination).Success,Is.True);
                Assert.That(new[]{File.ReadAllText(where.ProfilePath),File.ReadAllText(where.WorldPath)},Is.EqualTo(before));
                Assert.That(File.ReadAllText(where.JournalPath),Is.EqualTo(committed),"Export preserves recovery evidence for cleanup.");
            }
            finally{section.Location=null;SaveFilePicker.Dialog=null;Directory.Delete(directory,true);}
        }

        [UnityTest] public IEnumerator SettingsImportConfirmsThenReplacesProgressAndCancelKeepsIt()
        {
            SeedLiveSave("Traveller");string package=TempFile("other.aevsave");Assert.That(PortableJourneySaves.Export(SaveLocation.Default,package).Success,Is.True);string[] exported=LiveDocuments();
            yield return OpenSettings();var section=Section;section.NavigationSuppressedForTests=true;string[] before=LiveDocuments();
            var fake=new FakeDialog{ImportPath=package};SaveFilePicker.Dialog=fake;
            try
            {
                yield return Click(section.ImportButton);Assert.That(section.Dialog.IsOpen,Is.True);Assert.That(section.Dialog.BodyText,Does.Contain("Traveller"));
                yield return Click(section.Dialog.CancelButton);Assert.That(LiveDocuments(),Is.EqualTo(before));Assert.That(CreatedBackups(),Is.Empty);
                SeedLiveSave("Current");before=LiveDocuments();
                yield return Click(section.ImportButton);yield return Click(section.Dialog.PrimaryButton);
                Assert.That(LiveDocuments()[0],Is.EqualTo(exported[0]));Assert.That(AppRoot.Instance.SavedProfile.CharacterName,Is.EqualTo("Traveller"));
                var backup=CreatedBackups().Single();
                Assert.That(File.ReadAllText(Path.Combine(SaveLocation.Default.BackupRoot,backup,"journey-profile.json")),Is.EqualTo(before[0]));
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(package);}
        }

        [UnityTest] public IEnumerator SettingsImportRejectsBadFilesWithoutTouchingProgress()
        {
            yield return OpenSettings();var section=Section;string[] before=LiveDocuments();
            string bad=TempFile("bad.aevsave");File.WriteAllText(bad,"definitely not a save");
            SaveFilePicker.Dialog=new FakeDialog{ImportPath=bad};
            try
            {
                yield return Click(section.ImportButton);
                Assert.That(section.Dialog.IsOpen,Is.True);Assert.That(section.Dialog.TitleText,Is.EqualTo("Save Could Not Be Loaded"));
                Assert.That(section.FeedbackLabel.text,Does.Contain("not an Aevareth save"));Assert.That(LiveDocuments(),Is.EqualTo(before));
            }
            finally{SaveFilePicker.Dialog=null;File.Delete(bad);}
        }
    }
}
