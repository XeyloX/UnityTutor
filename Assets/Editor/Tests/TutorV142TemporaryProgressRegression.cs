using System;
using System.IO;
using NUnit.Framework;

namespace TutorStudy.Tests
{
    public sealed class TutorV142TemporaryProgressRegression
    {
        private const string SavedLesson = "first-object";
        private const string PracticeLesson = "v142-temporary-progress";
        private const string SecondInstruction = "Explain how to verify movement in Play Mode.";
        private const string SecondHint = "Check all four directions.";
        private const string CorruptJson = "{";

        private string previousDeveloper;
        private string progressPath;
        private string temporaryPath;

        [SetUp]
        public void SetUp()
        {
            previousDeveloper = Path.GetFileName(Lessons.ActiveDeveloperStorage) == "TutorLessons-v1.json"
                ? "" : Lessons.ActiveDeveloper;
            Lessons.UseDeveloper("v142-recovery-" + Guid.NewGuid().ToString("N"));
            progressPath = Lessons.ActiveDeveloperStorage;
            temporaryPath = Lessons.ActiveTemporaryStorage;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                Lessons.UseDeveloper(previousDeveloper);
            }
            finally
            {
                foreach (string path in new[] { progressPath, temporaryPath })
                {
                    if (path == null) continue;
                    foreach (string suffix in new[] { "", ".tmp", ".previous" })
                    {
                        string candidate = path + suffix;
                        if (File.Exists(candidate)) File.Delete(candidate);
                    }
                }
            }
        }

        [Test]
        public void ReloadRestoresTemporaryLessonAtSavedStepWithRevealedHint()
        {
            SavePracticeProgress();

            Lessons.Reload();

            AssertPracticeProgress();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReloadRestoresTemporaryProgressFromCheckpointWhenPrimaryIsCorrupt(bool corruptLesson)
        {
            var pack = SavePracticeProgress();
            if (corruptLesson)
                Lessons.SetTemporary(pack);
            else
                Lessons.SaveProgress();
            string primary = corruptLesson ? temporaryPath : progressPath;
            Assert.That(File.Exists(primary + ".previous"), Is.True);
            File.WriteAllText(primary, CorruptJson);

            Lessons.Reload();

            AssertPracticeProgress();
            Assert.That(File.ReadAllText(primary), Is.EqualTo(CorruptJson));
        }

        [Test]
        public void ReloadKeepsSavedLessonUsableWhenTemporaryContentHasNoValidCheckpoint()
        {
            SavePracticeProgress();
            File.WriteAllText(temporaryPath, CorruptJson);

            Lessons.Reload();

            AssertSavedLesson();
            Assert.That(File.ReadAllText(temporaryPath), Is.EqualTo(CorruptJson));
        }

        [Test]
        public void OnlyConfirmedCloseRemovesTemporaryFilesAndReloadKeepsSavedSelection()
        {
            var pack = SavePracticeProgress();
            Lessons.SetTemporary(pack);
            File.Copy(temporaryPath, temporaryPath + ".tmp");
            Assert.That(File.Exists(temporaryPath + ".previous"), Is.True);
            Assert.That(Lessons.RequestCloseTemporary(), Is.True);

            Lessons.Reload();

            Assert.That(Lessons.ConfirmCloseTemporary(), Is.False, "Reload invalidates a pending close request.");
            AssertPracticeProgress();
            Assert.That(Lessons.RequestCloseTemporary(), Is.True);
            Assert.That(Lessons.ConfirmCloseTemporary(), Is.True);
            foreach (string suffix in new[] { "", ".tmp", ".previous" })
                Assert.That(File.Exists(temporaryPath + suffix), Is.False, "Close must remove the temporary file: " + suffix);

            Lessons.Reload();

            AssertSavedLesson();
        }

        [Test]
        public void SwitchingLessonsPreservesPracticeAcrossReloadAndExplicitCloseClearsIt()
        {
            SavePracticeProgress();
            Lessons.Select(SavedLesson);
            Lessons.Reload();
            AssertSavedLesson();
            Assert.AreEqual("Temporary movement practice",Lessons.PausedTitle);
            Assert.Throws<InvalidDataException>(()=>Lessons.SetTemporary(new Lessons.Pack{id="replacement",title="Other"}));
            Lessons.Reload();
            Assert.IsTrue(Lessons.ResumePaused());
            Lessons.Reload();
            AssertPracticeProgress();
            Assert.IsFalse(Lessons.ResumePaused());
            Lessons.ClearTemporary();
            Lessons.Reload();
            Assert.IsFalse(Lessons.ResumePaused());
            AssertSavedLesson();
        }

        [Test]
        public void PausedLessonBelongsOnlyToItsLearner()
        {
            SavePracticeProgress();
            string owner=Lessons.ActiveDeveloper;
            Lessons.Select(SavedLesson);
            Lessons.UseDeveloper("other-"+Guid.NewGuid().ToString("N"));
            Assert.IsNull(Lessons.PausedTitle);
            Assert.IsFalse(Lessons.ResumePaused());
            Lessons.UseDeveloper(owner);
            Assert.IsTrue(Lessons.ResumePaused());
            AssertPracticeProgress();
        }

        private static Lessons.Pack SavePracticeProgress()
        {
            Lessons.Select(SavedLesson);
            Lessons.ProgressFor(Lessons.FindPack(SavedLesson)).index = 1;
            Lessons.SetTemporary(new Lessons.Pack
            {
                id = PracticeLesson,
                title = "Temporary movement practice",
                steps = new[]
                {
                    new Lessons.Step { kind = "reviewCheckpoint", text = "Explain the movement implementation." },
                    new Lessons.Step { kind = "reviewCheckpoint", text = SecondInstruction, hint = SecondHint }
                }
            });
            var pack = Lessons.FindPack(PracticeLesson);
            var progress = Lessons.ProgressFor(pack);
            progress.index = 1;
            progress.hint = true;
            Lessons.SaveProgress();
            return pack;
        }

        private static void AssertPracticeProgress()
        {
            Assert.That(Lessons.Current().items, Is.SupersetOf(new[]
            {
                "id=" + PracticeLesson, "temporary=true", "index=1", "total=2",
                "step=" + SecondInstruction, "hintRevealed=true", "hint=" + SecondHint
            }));
        }

        private static void AssertSavedLesson()
        {
            Assert.That(Lessons.Current().items, Is.SupersetOf(new[]
            {
                "id=" + SavedLesson, "temporary=false", "selected=true", "index=1"
            }));
        }
    }
}
