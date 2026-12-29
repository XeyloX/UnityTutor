using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TutorStudy.Fixtures;
using UnityEngine;

namespace TutorStudy.Tests
{
    public sealed class TutorV142GuidanceRegression
    {
        private const string EmptyScriptPath = "Assets/TutorFixtureScripts/V141EmptyMovement.cs";

        private static string NewTempPath(string label) =>
            Path.Combine(Path.GetTempPath(), "tutor-v142-" + label + "-" + Guid.NewGuid().ToString("N") + ".json");

        private static void DeleteSuffixes(string path)
        {
            if(string.IsNullOrEmpty(path)) return;
            foreach(string suffix in new[] {"", ".previous", ".tmp", ".corrupt"})
                try { if(File.Exists(path + suffix)) File.Delete(path + suffix); } catch { }
        }

        private static string Unique(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        [Test]
        public void ReviewGuidanceDistinguishesImplementExplainAndTestWithoutHintLeak()
        {
            var implement = new Lessons.Step {
                text = "Implement basic WASD movement.", kind = "reviewCheckpoint", target = "Player",
                hint = "PRIVATE_V142_IMPLEMENT_HINT: read Vector2 input and call CharacterController.Move."
            };
            var test = new Lessons.Step {
                text = "Test in Play Mode that WASD moves the player.", kind = "reviewCheckpoint", target = "Player",
                hint = "PRIVATE_V142_TEST_HINT: press W and watch the Transform."
            };
            var explain = new Lessons.Step {
                text = "Explain how PlayerMovement.Update turns input into movement.", kind = "reviewCheckpoint", target = "Player",
                hint = "PRIVATE_V142_EXPLAIN_HINT: gravity is applied before Move."
            };
            var pack = new Lessons.Pack {
                id = "v142-review-pack", title = "Checkpoint basics",
                steps = new[] {implement, test, explain}
            };

            Assert.AreEqual("implement", TutorTeaching.ReviewKind(implement));
            Assert.AreEqual("test", TutorTeaching.ReviewKind(test));
            Assert.AreEqual("explain", TutorTeaching.ReviewKind(explain));
            Assert.AreEqual("Implement basic WASD movement", TutorTeaching.ReviewPrompt(implement));
            Assert.AreEqual("Test in Play Mode that WASD moves the player", TutorTeaching.ReviewPrompt(test));

            string[] cues = TutorTeaching.KeywordCues(implement);
            CollectionAssert.Contains(cues, "WASD");
            CollectionAssert.Contains(cues, "movement");
            Assert.IsFalse(string.Join(" ", cues).Contains("Vector2"), "Cues must not copy solution details from hidden hints.");

            Assert.AreEqual("Implement basic WASD movement, then ask your AI tutor to check your work.",
                TutorLearningPanel.ReviewInstruction(pack, implement, false));
            string independentImplement = TutorLearningPanel.ReviewInstruction(pack, implement, true);
            StringAssert.StartsWith("Attempt this task first without step-by-step help:", independentImplement);
            StringAssert.Contains("Implement basic WASD movement", independentImplement);
            StringAssert.DoesNotContain("PRIVATE_V142", independentImplement);
            StringAssert.DoesNotContain("Vector2", independentImplement);

            Assert.AreEqual("Test in Play Mode that WASD moves the player, then ask your AI tutor to check the observed result.",
                TutorLearningPanel.ReviewInstruction(pack, test, false));
            StringAssert.StartsWith("Attempt this test yourself first:", TutorLearningPanel.ReviewInstruction(pack, test, true));
            Assert.AreEqual("Explain your work to your AI tutor.", TutorLearningPanel.ReviewInstruction(pack, explain, false));

            var failed = new Lessons.Check {passed = false};
            var passed = new Lessons.Check {passed = true};
            Assert.AreEqual(TutorLearningPanel.ReviewInstruction(pack, implement), TutorLearningPanel.NextAction(implement, failed));
            Assert.AreEqual(TutorLearningPanel.ReviewInstruction(pack, implement), TutorLearningPanel.Feedback(implement, failed));
            Assert.AreEqual(TutorLearningPanel.ReviewInstruction(pack, test), TutorLearningPanel.NextAction(test, failed));
            Assert.AreEqual("Explain your work to your AI tutor.", TutorLearningPanel.NextAction(explain, failed));
            Assert.AreEqual("After the review, continue.", TutorLearningPanel.Feedback(explain, failed));
            Assert.AreEqual("Review complete.", TutorLearningPanel.NextAction(implement, passed));
            Assert.AreEqual("Review complete.", TutorLearningPanel.Feedback(test, passed));

            StringAssert.Contains("implements", TutorLearningPanel.ExpectedText(implement));
            StringAssert.Contains("tests the behavior in Play Mode", TutorLearningPanel.ExpectedText(test));
            Assert.AreEqual("Learner explanation and external review confirmation", TutorLearningPanel.ExpectedText(explain));
            StringAssert.Contains("attestation only", TutorLearningPanel.ExpectedText(implement));
            StringAssert.Contains("not gameplay proof", TutorLearningPanel.ExpectedText(test));

            LessonStepGuide guide = TutorLessonGuide.For(pack, 0, implement, false);
            Assert.AreEqual("learner-review", guide.validationIntent);
            CollectionAssert.Contains(guide.keywordCues, "WASD");
            Assert.IsTrue(guide.howTo.Length >= 1);
            Assert.IsTrue(guide.howTo.Any(line => line.Contains("Optional cues") && line.Contains("WASD")),
                "Review guidance should expose optional contextual keyword cues.");
            string guideJson = JsonUtility.ToJson(guide);
            Assert.IsFalse(guideJson.Contains("PRIVATE_V142"), "Guide must never read or expose hidden hints.");
            Assert.IsFalse(guideJson.Contains("CharacterController.Move"), "Guide must not leak the hidden solution.");
        }

        [Test]
        public void IndependentAttemptFirstGuidanceAppliesToCodeAndEditorTasks()
        {
            string oldDev = Lessons.ActiveDeveloper;
            string dev = Unique("v142-independent");
            string profilePath = null;
            try
            {
                Lessons.UseDeveloper(dev);
                profilePath = Lessons.ActiveDeveloperStorage;

                var scriptStep = new Lessons.Step {
                    text = "Implement your movement script.\nIn the Project window, create Assets/PlayerMovement.cs.\nIn your code editor, write Update to read input.",
                    kind = "scriptAsset", target = "Assets/PlayerMovement.cs", value = "PlayerMovement",
                    hint = "PRIVATE_V142_CODE_HINT: use Vector2 and CharacterController.Move."
                };
                var derivedScript = new Lessons.Step {
                    text = "Implement your movement script.", kind = "scriptAsset", target = "Assets/PlayerMovement.cs",
                    value = "PlayerMovement", hint = "PRIVATE_V142_DERIVED_HINT."
                };
                var editorStep = new Lessons.Step {
                    text = "Add a Character Controller to the player.\nSelect Player in the Hierarchy.\nInspector > Add Component > Character Controller",
                    kind = "component", target = "Player", component = "CharacterController",
                    hint = "PRIVATE_V142_EDITOR_HINT: use Add Component."
                };
                var guidePack = new Lessons.Pack {
                    id = Unique("v142-guide-pack"), title = "Guidance fixture",
                    steps = new[] {scriptStep, derivedScript, editorStep}
                };

                LessonStepGuide independentCode = TutorLessonGuide.For(guidePack, 0, scriptStep, true);
                Assert.IsTrue(independentCode.independentPractice);
                string independentCodeText = string.Join(" ", independentCode.howTo);
                StringAssert.Contains("Attempt this code task yourself first", independentCodeText);
                StringAssert.Contains("Optional cues:", independentCodeText);
                CollectionAssert.Contains(independentCode.keywordCues, "PlayerMovement");
                StringAssert.DoesNotContain("In the Project window", independentCodeText);
                StringAssert.DoesNotContain("In your code editor", independentCodeText);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(independentCode));

                LessonStepGuide guidedCode = TutorLessonGuide.For(guidePack, 0, scriptStep, false);
                Assert.IsFalse(guidedCode.independentPractice);
                string guidedCodeText = string.Join(" ", guidedCode.howTo);
                StringAssert.Contains("In the Project window", guidedCodeText);
                StringAssert.Contains("In your code editor", guidedCodeText);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(guidedCode));

                LessonStepGuide derivedGuided = TutorLessonGuide.For(guidePack, 1, derivedScript, false);
                string derivedGuidedText = string.Join(" ", derivedGuided.howTo);
                StringAssert.Contains("Implement the behavior inside the class", derivedGuidedText);
                StringAssert.Contains("empty lifecycle methods compile but do nothing", derivedGuidedText);
                LessonStepGuide derivedIndependent = TutorLessonGuide.For(guidePack, 1, derivedScript, true);
                string derivedIndependentText = string.Join(" ", derivedIndependent.howTo);
                StringAssert.Contains("Attempt this code task yourself first", derivedIndependentText);
                StringAssert.DoesNotContain("Implement the behavior inside the class", derivedIndependentText);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(derivedIndependent));

                LessonStepGuide independentEditor = TutorLessonGuide.For(guidePack, 2, editorStep, true);
                string independentEditorText = string.Join(" ", independentEditor.howTo);
                StringAssert.Contains("Attempt this Editor task yourself first", independentEditorText);
                StringAssert.Contains("Optional cues:", independentEditorText);
                StringAssert.DoesNotContain("Inspector > Add Component", independentEditorText);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(independentEditor));

                LessonStepGuide guidedEditor = TutorLessonGuide.For(guidePack, 2, editorStep, false);
                StringAssert.Contains("Inspector > Add Component", string.Join(" ", guidedEditor.howTo));

                var codePack = new Lessons.Pack {
                    id = Unique("v142-code-pack"), title = "Code guidance fixture",
                    steps = new[] {scriptStep}
                };
                Lessons.SetTemporary(codePack);
                var independentPlan = TutorAdaptiveTeaching.Create(codePack.id, 0, "teaching", 2, true);
                Assert.IsTrue(independentPlan.independent);
                Assert.AreEqual(2, independentPlan.assistanceLevel);
                Assert.AreEqual(3, independentPlan.progressiveSteps.Length);
                StringAssert.Contains("independently first", independentPlan.oneNextStep);
                StringAssert.Contains("coding task", independentPlan.oneNextStep);
                StringAssert.DoesNotContain("one visible step at a time", independentPlan.oneNextStep);
                StringAssert.Contains("Optional cues if asked", independentPlan.oneNextStep);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(independentPlan));

                var guidedPlan = TutorAdaptiveTeaching.Create(codePack.id, 0, "teaching", 2, false);
                Assert.IsFalse(guidedPlan.independent);
                StringAssert.Contains("Guide this coding task one visible step at a time", guidedPlan.oneNextStep);
                StringAssert.DoesNotContain("independently first", guidedPlan.oneNextStep);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(guidedPlan));

                StringAssert.StartsWith("Implement your movement script", TutorLearningPanel.ReviewInstruction(codePack, scriptStep, false));
                StringAssert.Contains("Attempt this task first", TutorLearningPanel.ReviewInstruction(codePack, scriptStep, true));
                StringAssert.DoesNotContain("PRIVATE_V142", TutorLearningPanel.ReviewInstruction(codePack, scriptStep, true));

                Lessons.ClearTemporary();
                var editorPack = new Lessons.Pack {
                    id = Unique("v142-editor-pack"), title = "Editor guidance fixture",
                    steps = new[] {editorStep}
                };
                Lessons.SetTemporary(editorPack);
                var editorIndependentPlan = TutorAdaptiveTeaching.Create(editorPack.id, 0, "teaching", 2, true);
                StringAssert.Contains("Editor task", editorIndependentPlan.oneNextStep);
                StringAssert.Contains("independently first", editorIndependentPlan.oneNextStep);
                StringAssert.DoesNotContain("one visible step at a time", editorIndependentPlan.oneNextStep);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(editorIndependentPlan));

                var editorGuidedPlan = TutorAdaptiveTeaching.Create(editorPack.id, 0, "teaching", 2, false);
                StringAssert.Contains("Guide this Editor task one visible step at a time", editorGuidedPlan.oneNextStep);
                StringAssert.DoesNotContain("independently first", editorGuidedPlan.oneNextStep);
                StringAssert.DoesNotContain("PRIVATE_V142", JsonUtility.ToJson(editorGuidedPlan));
            }
            finally
            {
                try { if(Lessons.ConfirmationPending || Lessons.CloseConfirmationPending) Lessons.CancelPendingUi(); } catch { }
                try { Lessons.ClearTemporary(); } catch { }
                try { Lessons.UseDeveloper(oldDev ?? ""); } catch { }
                DeleteSuffixes(profilePath);
            }
        }

        [Test]
        public void CompletedSetupPendingEvidenceIsTerminalNotGroundFirstStepAndPreservesEvidenceAndAssistance()
        {
            string oldDev = Lessons.ActiveDeveloper;
            string oldEvidence = TutorLessonEvidence.StorePathOverride;
            string store = NewTempPath("pending-evidence");
            string dev = Unique("v142-pending");
            string groundName = Unique("V142Ground");
            string playerName = Unique("V142Player");
            GameObject ground = null;
            GameObject player = null;
            string profilePath = null;
            TutorLessonEvidence.StorePathOverride = store;
            try
            {
                ground = new GameObject(groundName);
                player = new GameObject(playerName);
                player.AddComponent<V141EmptyMovement>();
                Lessons.UseDeveloper(dev);
                profilePath = Lessons.ActiveDeveloperStorage;
                string packId = Unique("v142-pending-pack");
                var pack = new Lessons.Pack {
                    id = packId, title = "Pending evidence setup",
                    steps = new[] {
                        new Lessons.Step {text = "Create the ground plane.", kind = "exists", target = groundName, hint = "PRIVATE_V142_GROUND_HINT"},
                        new Lessons.Step {text = "Create the player object.", kind = "exists", target = playerName, hint = "PRIVATE_V142_PLAYER_HINT"},
                        new Lessons.Step {text = "Implement the movement script.", kind = "scriptAsset", target = EmptyScriptPath, value = "V141EmptyMovement", hint = "PRIVATE_V142_SCRIPT_HINT"},
                        new Lessons.Step {text = "Attach the script to the player.", kind = "script", target = playerName, component = "V141EmptyMovement", value = EmptyScriptPath, hint = "PRIVATE_V142_ATTACH_HINT"},
                        new Lessons.Step {
                            text = "Review your player movement setup.\nIn Play Mode test that WASD moves the player and ask your tutor to run a runtime movement check.\nWhy: Runtime behavior and an explanation show the setup works.",
                            kind = "reviewCheckpoint", target = playerName, hint = "PRIVATE_V142_REVIEW_HINT"
                        }
                    }
                };
                Lessons.SetTemporary(pack);
                var progress = Lessons.ProgressFor(pack);
                progress.index = 4; progress.hint = false; Lessons.SaveProgress();
                Assert.IsTrue(Lessons.RequestReviewCheckpointConfirmation(pack, 4));
                Assert.IsTrue(Lessons.ConfirmPendingReview(), "The review confirmation advances past the learner attestation step.");
                Assert.AreEqual(5, Lessons.ProgressFor(pack).index, "All authored steps are finished.");

                var assess = TutorTeaching.Assess(packId, 0);
                Assert.IsTrue(assess.stepsComplete && assess.evidencePending);
                Assert.IsFalse(assess.complete || assess.verified);
                Assert.AreEqual("evidence-pending", assess.status);
                Assert.IsTrue(assess.implementationRequired && !assess.implementationVerified);
                Assert.IsTrue(assess.runtimeRequired && !assess.runtimeVerified);
                Assert.AreEqual("stub", assess.implementationEvidence);
                Assert.AreEqual("not-verified", assess.runtimeEvidence);
                Assert.AreEqual("attestation-only", assess.knowledgeEvidence);
                CollectionAssert.Contains(assess.missingEvidence, "implementation");
                CollectionAssert.Contains(assess.missingEvidence, "runtime");

                for(int level = 0; level <= 5; level++)
                {
                    var plan = TutorAdaptiveTeaching.Create(packId, 0, "teaching", level, false);
                    Assert.AreEqual(level, plan.assistanceLevel);
                    Assert.AreEqual(TutorAdaptiveTeaching.AssistanceLabels[level], plan.assistanceLabel);
                    Assert.AreEqual(level + 1, plan.progressiveSteps.Length);
                    Assert.AreEqual(level + 1, plan.hint.progressiveSteps.Length);
                    Assert.IsTrue(plan.hint.redacted && !plan.hint.rawHintDisclosed);
                    Assert.IsFalse(plan.hint.available || plan.hint.revealed, "Finished steps must not advertise stale hidden hints.");
                    Assert.AreEqual("implementation-evidence-required", plan.classification);
                    Assert.IsFalse(plan.complete);
                    Assert.IsTrue(plan.lessonEvidence.pending && !plan.lessonEvidence.verified);
                    StringAssert.StartsWith("Next:", plan.oneNextStep);
                    StringAssert.Contains("implementation", plan.oneNextStep);
                    StringAssert.Contains("not implementation or runtime proof", plan.oneNextStep);
                    StringAssert.Contains("Optional cues if asked", plan.oneNextStep);
                    StringAssert.Contains("Play Mode", plan.oneNextStep);
                    StringAssert.Contains("Finish the required lesson evidence", plan.objective);
                    StringAssert.Contains("implementation", plan.objective);
                    StringAssert.DoesNotContain(groundName, plan.objective);
                    StringAssert.DoesNotContain(groundName, plan.practiceExercise);
                    StringAssert.DoesNotContain(groundName, plan.oneNextStep);
                    Assert.AreEqual(3, plan.alternatives.Length);
                    StringAssert.DoesNotContain(groundName, string.Join(" ", plan.alternatives));
                    string planJson = JsonUtility.ToJson(plan);
                    Assert.IsFalse(planJson.Contains(groundName), "Completed setup must not fall back to the Ground first step.");
                    Assert.IsFalse(planJson.Contains("Create the ground plane."));
                    Assert.IsFalse(planJson.Contains("PRIVATE_V142"));
                    Assert.AreEqual(5, Lessons.ProgressFor(pack).index, "Planning must leave progress unchanged.");
                }

                var view = TutorLearningPanel.Capture();
                Assert.IsFalse(view.complete);
                Assert.IsTrue(view.stepsComplete && view.evidencePending);
                Assert.AreEqual("evidence-pending", view.status);
                Assert.AreEqual("implementation-evidence-required", view.classification);
                Assert.AreEqual("stub", view.implementationEvidence);
                Assert.AreEqual("not-verified", view.runtimeEvidence);
                Assert.AreEqual("attestation-only", view.knowledgeEvidence);
                Assert.That(view.feedback, Does.Contain("stub"));
                Assert.That(view.boundary, Does.Contain("review"));
                StringAssert.Contains("evidence", view.progressLabel);
                StringAssert.Contains("evidence", view.taskTitle);
                Assert.AreEqual("evidence", view.reviewKind);
                StringAssert.StartsWith("Next:", view.instruction);
                StringAssert.Contains("implementation", view.instruction);
                Assert.AreEqual(view.instruction, view.nextAction);
                Assert.IsTrue(view.taskHowTo != null && view.taskHowTo.Length > 0);
                StringAssert.Contains("implementation", string.Join(" ", view.taskHowTo));
                StringAssert.DoesNotContain(groundName, string.Join(" ", view.taskHowTo));
                CollectionAssert.Contains(view.keywordCues, "implementation");
                CollectionAssert.DoesNotContain(view.keywordCues, groundName);
                CollectionAssert.Contains(view.missingEvidence, "implementation");
                CollectionAssert.Contains(view.missingEvidence, "runtime");
                Assert.IsFalse(view.hintAvailable || view.hintRevealed || view.hintTextIncluded || view.rawHintDisclosed);
                string viewJson = JsonUtility.ToJson(view);
                Assert.IsFalse(viewJson.Contains(groundName), "Learning view must not show the Ground first step after setup finishes.");
                Assert.IsFalse(viewJson.Contains("Create the ground plane."));
                Assert.IsFalse(viewJson.Contains("PRIVATE_V142"));
            }
            finally
            {
                try { if(Lessons.ConfirmationPending || Lessons.CloseConfirmationPending) Lessons.CancelPendingUi(); } catch { }
                try { Lessons.ClearTemporary(); } catch { }
                try { Lessons.UseDeveloper(oldDev ?? ""); } catch { }
                TutorLessonEvidence.StorePathOverride = oldEvidence;
                DeleteSuffixes(store);
                DeleteSuffixes(profilePath);
                if(player != null) UnityEngine.Object.DestroyImmediate(player);
                if(ground != null) UnityEngine.Object.DestroyImmediate(ground);
            }
        }
    }
}
