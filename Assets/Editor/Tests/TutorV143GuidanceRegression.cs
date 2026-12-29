using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TutorStudy.Tests
{
    public sealed class TutorV143GuidanceRegression
    {
        private const string PrivateHint = "PRIVATE_V143_GUIDANCE_HINT";

        [Test]
        public void IndependentCodeCuesDoNotMineTheWalkthroughOrRationaleForAnswers()
        {
            var step = new Lessons.Step {
                kind = "scriptAsset", target = "Assets/WheelDriver.cs", value = "WheelDriver",
                text = "Implement the steering script.\nCall WheelCollider.GetGroundHit.\nWhy: Use SteerAssist.",
                hint = PrivateHint
            };
            var pack = new Lessons.Pack {id = "steering", steps = new[] {step}};

            var independent = TutorLessonGuide.For(pack, 0, step, true);
            CollectionAssert.Contains(independent.keywordCues, "WheelDriver");
            Assert.AreEqual(1, independent.keywordCues.Count(cue => cue == "WheelDriver"));
            string visible = JsonUtility.ToJson(independent);
            StringAssert.DoesNotContain("GetGroundHit", visible);
            StringAssert.DoesNotContain("SteerAssist", visible);
            StringAssert.DoesNotContain(PrivateHint, visible);
            StringAssert.Contains("GetGroundHit", string.Join(" ", TutorLessonGuide.For(pack, 0, step, false).howTo));
        }

        [Test]
        public void EditorCuesPointToTheControlAreaWithoutListingAcceptedValues()
        {
            var step = new Lessons.Step {
                kind = "component", target = "Marker", component = "BoxCollider",
                alternatives = new[] {"SphereCollider", "BoxCollider"},
                text = "Give the marker a collision shape.\nSelect Marker in the Hierarchy.\nOptional cues: BoxCollider.",
                hint = PrivateHint
            };
            var pack = new Lessons.Pack {id = "marker", steps = new[] {step}};
            var guide = TutorLessonGuide.For(pack, 0, step, true);

            CollectionAssert.Contains(guide.keywordCues, "Inspector");
            CollectionAssert.DoesNotContain(guide.keywordCues, "Marker");
            CollectionAssert.DoesNotContain(guide.keywordCues, "BoxCollider");
            CollectionAssert.DoesNotContain(guide.keywordCues, "SphereCollider");
            Assert.AreEqual(1, guide.howTo.Count(line => line.StartsWith("Optional cues:", StringComparison.Ordinal)));
        }

        [Test]
        public void IndependentImplementationCheckpointOmitsAuthoredRecipe()
        {
            var step = new Lessons.Step {
                kind = "reviewCheckpoint", text = "Implement WASD movement.\nCall CharacterController.Move in Update.",
                hint = PrivateHint
            };
            var pack = new Lessons.Pack {id = "checkpoint", steps = new[] {step}};

            var independent = TutorLessonGuide.For(pack, 0, step, true);
            CollectionAssert.Contains(independent.keywordCues, "WASD");
            StringAssert.Contains("yourself first", string.Join(" ", independent.howTo));
            StringAssert.DoesNotContain("CharacterController.Move", JsonUtility.ToJson(independent));
            StringAssert.Contains("CharacterController.Move", string.Join(" ", TutorLessonGuide.For(pack, 0, step, false).howTo));
        }

        [Test]
        public void IndependentGuideDoesNotAdvertiseCuesWhenNoneApply()
        {
            var step = new Lessons.Step {kind = "saved", text = "Save the scene.", hint = PrivateHint};
            var pack = new Lessons.Pack {id = "save-scene", steps = new[] {step}};
            var guide = TutorLessonGuide.For(pack, 0, step, true);

            CollectionAssert.IsEmpty(guide.keywordCues);
            StringAssert.DoesNotContain("cue", string.Join(" ", guide.howTo));
        }

        [Test]
        public void TeachingPlanWalksThroughVisibleActionsOnlyInGuidedMode()
        {
            WithLesson((pack, learner) =>
            {
                var guided = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 5);
                StringAssert.Contains("Select the marker in the Hierarchy", guided.oneNextStep);
                StringAssert.DoesNotContain("SphereCollider", guided.oneNextStep);
                StringAssert.Contains("SphereCollider", guided.progressiveSupport[5]);
                Assert.AreEqual(6, guided.hint.progressiveSteps.Length);

                var noHint = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 0);
                StringAssert.DoesNotContain("Select the marker in the Hierarchy", noHint.oneNextStep);

                var nudge = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 2);
                StringAssert.Contains("Inspector", nudge.oneNextStep);
                StringAssert.DoesNotContain("SphereCollider", nudge.oneNextStep + string.Join(" ", nudge.progressiveSupport));

                TutorPractice.Independent = true;
                var independent = TutorAdaptiveTeaching.Create(pack.id, 0, "practice", 5);
                StringAssert.Contains("independently first", independent.oneNextStep);
                StringAssert.DoesNotContain("SphereCollider", independent.objective + independent.practiceExercise +
                    independent.oneNextStep + string.Join(" ", independent.progressiveSupport) +
                    string.Join(" ", independent.hint.progressiveSteps));
                StringAssert.DoesNotContain(PrivateHint, JsonUtility.ToJson(independent));

                var diagnostic = TutorAdaptiveTeaching.Create(pack.id, 1, "diagnostic", 5);
                StringAssert.Contains("do not change progress", diagnostic.oneNextStep);
                StringAssert.DoesNotContain("CustomSteering", string.Join(" ", diagnostic.progressiveSupport));
            });
        }

        [Test]
        public void AttemptAndHintEvidenceOnlyChangeGuidanceForTheMatchingStep()
        {
            WithLesson((pack, learner) =>
            {
                var progress = Lessons.ProgressFor(pack);
                var fresh = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 2, true);
                StringAssert.Contains("independently first", fresh.oneNextStep);

                progress.hint = true;
                TutorAttemptLedger.Record(learner, pack.id, 0, "practice", "failed", "Private attempt note", true);
                var other = TutorAdaptiveTeaching.Create(pack.id, 1, "teaching", 2, true);
                Assert.IsFalse(other.hint.revealed, "The reveal belongs to the current step, not the requested step.");
                StringAssert.Contains("independently first", other.oneNextStep);

                progress.hint = false;
                var retry = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 2, true);
                StringAssert.Contains("retry", retry.oneNextStep);
                StringAssert.DoesNotContain("revealed", string.Join(" ", retry.progressiveSupport));

                progress.hint = true;
                var resumed = TutorAdaptiveTeaching.Create(pack.id, 0, "teaching", 2, true, null, null, "more");
                Assert.IsTrue(resumed.hint.revealed);
                StringAssert.Contains("attempt", resumed.oneNextStep);
                StringAssert.DoesNotContain("independently first", resumed.oneNextStep);
                StringAssert.Contains("revealed", string.Join(" ", resumed.progressiveSupport));
                Assert.AreEqual(2, resumed.assistanceLevel);
                Assert.AreEqual(3, resumed.hint.progressiveSteps.Length);
                StringAssert.DoesNotContain(PrivateHint, JsonUtility.ToJson(resumed));
                StringAssert.DoesNotContain("Private attempt note", JsonUtility.ToJson(resumed));
                Assert.IsTrue(progress.hint);
                Assert.AreEqual(0, progress.index);
            });
        }

        private static void WithLesson(Action<Lessons.Pack, string> test)
        {
            string previousDeveloper = Path.GetFileName(Lessons.ActiveDeveloperStorage) == "TutorLessons-v1.json"
                ? "" : Lessons.ActiveDeveloper;
            string previousStore = TutorAttemptLedger.StorePathOverride;
            string learner = "v143-guidance-" + Guid.NewGuid().ToString("N");
            string path = Path.Combine(Path.GetTempPath(), learner + ".json");
            string profile = null;
            try
            {
                Lessons.UseDeveloper(learner);
                profile = Lessons.ActiveDeveloperStorage;
                TutorAttemptLedger.StorePathOverride = path;
                TutorPractice.Independent = false;
                var pack = new Lessons.Pack {
                    id = learner, title = "Guidance fixture",
                    steps = new[] {
                        new Lessons.Step {
                            kind = "component", target = learner, component = "SphereCollider", hint = PrivateHint,
                            text = "Give the marker a collision shape.\nSelect the marker in the Hierarchy.\nIn the Inspector, add a SphereCollider."
                        },
                        new Lessons.Step {
                            kind = "reviewCheckpoint", hint = PrivateHint,
                            text = "Implement steering.\nCall CustomSteering.Apply."
                        }
                    }
                };
                Lessons.SetTemporary(pack);
                test(pack, learner);
            }
            finally
            {
                Lessons.ClearTemporary();
                TutorPractice.Independent = false;
                Lessons.UseDeveloper(previousDeveloper);
                TutorAttemptLedger.StorePathOverride = previousStore;
                foreach(string file in new[] {path, profile}.Where(file => !string.IsNullOrEmpty(file)))
                    foreach(string suffix in new[] {"", ".previous", ".tmp", ".corrupt"})
                        File.Delete(file + suffix);
            }
        }
    }
}
