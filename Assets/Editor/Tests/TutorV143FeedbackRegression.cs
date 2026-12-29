using System;
using System.IO;
using NUnit.Framework;

namespace TutorStudy.Tests
{
    public sealed class TutorV143FeedbackRegression
    {
        private const string ScriptPath = "Assets/PlayerMovement.cs";

        private static readonly Lessons.Step CodeTask = new Lessons.Step
        {
            kind = "scriptAsset", target = ScriptPath, value = "PlayerMovement",
            text = "Implement movement.", hint = "Hidden solution."
        };

        [Test]
        public void MissingScriptNamesTheFileToCreate()
        {
            var script = new TutorLessonEvidence.ScriptInspection
            {
                state = "not-verified", summary = "Script file was not found at " + ScriptPath + "."
            };
            var action = TutorLearningPanel.CodeTaskNextAction(CodeTask, new Lessons.Check(), script, false, "en");
            Assert.That(action, Does.StartWith("Create ").And.Contain(ScriptPath));
        }

        [Test]
        public void CompiledStubStillAsksForImplementation()
        {
            var script = TutorLessonEvidence.InspectSource(ScriptPath, "class PlayerMovement { void Update() {} }", CodeTask.value);
            var action = TutorLearningPanel.CodeTaskNextAction(CodeTask, new Lessons.Check {passed = true}, script, true, "en");
            Assert.That(action, Does.Contain("empty methods").And.Contain("yourself").And.Not.Contain(CodeTask.hint));
        }

        [Test]
        public void UnreadableSourceDoesNotAskTheLearnerToRecreateIt()
        {
            var script = new TutorLessonEvidence.ScriptInspection
            {
                state = "not-verified", summary = "Script source could not be read: IOException."
            };
            var action = TutorLearningPanel.CodeTaskNextAction(CodeTask, new Lessons.Check {passed = true}, script, false, "en");
            Assert.That(action, Does.Contain("opened").And.Not.Contain("Create").And.Not.Contain("IOException"));
        }

        [Test]
        public void ExecutableCodeOffersReviewInTheSelectedPracticeMode()
        {
            var script = TutorLessonEvidence.InspectSource(ScriptPath,
                "class PlayerMovement { int steps; void Update() { steps++; } }", CodeTask.value);
            var check = new Lessons.Check {passed = true};
            var guided = TutorLearningPanel.CodeTaskNextAction(CodeTask, check, script, false, "en");
            var independent = TutorLearningPanel.CodeTaskNextAction(CodeTask, check, script, true, "en");

            Assert.That(guided, Does.Contain("review your code").And.Not.Contain("verified"));
            Assert.That(independent, Does.Contain("your attempt").And.Not.Contain("verified"));
            Assert.That(TutorLearningPanel.CodeTaskNextAction(CodeTask, check, script, false, "he"),
                Does.Contain("לבדוק"));
            Assert.That(TutorLearningPanel.CodeTaskNextAction(CodeTask, new Lessons.Check(), script, false, "en"),
                Does.Contain("compile").And.Not.Contain("review"));
        }

        [Test]
        public void EarlierFailureTakesPrecedenceOverCodeFeedback()
        {
            var check = new Lessons.Check {detail = "Earlier step 1 needs work."};
            Assert.That(TutorLearningPanel.CodeTaskNextAction(CodeTask, check, null, false, "en"), Is.EqualTo(check.detail));
        }

        [Test]
        public void LearningViewUsesTheCurrentScriptsEvidenceWithoutAdvancing()
        {
            const string fixturePath = "Assets/TutorFixtureScripts/V141EmptyMovement.cs";
            string previousDeveloper = Path.GetFileName(Lessons.ActiveDeveloperStorage) == "TutorLessons-v1.json"
                ? "" : Lessons.ActiveDeveloper;
            string id = "v143-feedback-" + Guid.NewGuid().ToString("N");
            Lessons.UseDeveloper(id);
            string profilePath = Lessons.ActiveDeveloperStorage;
            try
            {
                Lessons.SetTemporary(new Lessons.Pack
                {
                    id = id, title = "Movement practice",
                    steps = new[]
                    {
                        new Lessons.Step
                        {
                            kind = "scriptAsset", target = fixturePath, value = "V141EmptyMovement",
                            text = "Write the movement behavior.", hint = "Hidden movement solution."
                        }
                    }
                });
                var pack = Lessons.FindPack(id);
                var view = TutorLearningPanel.Capture();
                Assert.That(view.checkPassed, Is.True, "The asset check only needs a compiled script.");
                Assert.That(view.feedback, Does.Contain("empty methods"));
                Assert.That(view.nextAction, Is.EqualTo(view.feedback));
                Assert.That(view.instruction, Is.EqualTo(pack.steps[0].text));
                Assert.That(view.feedback, Does.Not.Contain(pack.steps[0].hint));
                Assert.That(Lessons.ProgressFor(pack).index, Is.Zero);
            }
            finally
            {
                try { Lessons.ClearTemporary(); }
                finally
                {
                    Lessons.UseDeveloper(previousDeveloper);
                    foreach(var suffix in new[] {"", ".previous", ".tmp", ".corrupt"})
                        File.Delete(profilePath + suffix);
                }
            }
        }

        [Test]
        public void ReviewAttestationLeavesPlayModeCheckPending()
        {
            var assess = new TutorTeaching.Assessment
            {
                stepsComplete = true, evidencePending = true, knowledgeAttested = true,
                implementationEvidence = "verified", runtimeEvidence = "not-verified",
                missingEvidence = new[] {"runtime"}
            };
            Assert.That(TutorLearningPanel.PendingNextAction(assess, "en"),
                Does.Contain("run the Play Mode check").And.Not.Contain("implementation"));

            assess.implementationEvidence = "stub";
            assess.missingEvidence = new[] {"implementation", "runtime"};
            Assert.That(TutorLearningPanel.PendingNextAction(assess, "en"),
                Does.Contain("Finish the implementation").And.Not.Contain("run the Play Mode check"));
        }
    }
}
