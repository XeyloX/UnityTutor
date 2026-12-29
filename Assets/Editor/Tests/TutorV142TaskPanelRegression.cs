using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TutorStudy.Fixtures;
using UnityEditor;
using UnityEngine;

namespace TutorStudy.Tests
{
    public sealed class TutorV142TaskPanelRegression
    {
        private static readonly string[] ExpectedToolbarOrder = {"lessons.hint", "lessons.highlight", "lessons.back", "lessons.next"};

        private static List<TutorLayoutRecord> Records() => new List<TutorLayoutRecord>(TutorAccessibilityUI.LastFrame);

        private static string Unique(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        private static string TempPath(string label) =>
            Path.Combine(Path.GetTempPath(), "tutor-v142-" + label + "-" + Guid.NewGuid().ToString("N") + ".json");

        private static void DeleteFileSuffixes(string path)
        {
            if(string.IsNullOrEmpty(path)) return;
            foreach(string suffix in new[] {"", ".previous", ".tmp", ".corrupt"})
            {
                try { if(File.Exists(path + suffix)) File.Delete(path + suffix); } catch { }
            }
        }

        private static void RepaintNow(EditorWindow window)
        {
            var repaint = typeof(EditorWindow).GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(repaint, "EditorWindow.RepaintImmediately must be available for actual GUI layout verification.");
            repaint.Invoke(window, null);
        }

        private static void DestroyStudyWindows()
        {
            foreach(var window in Resources.FindObjectsOfTypeAll<StudyWindow>()) UnityEngine.Object.DestroyImmediate(window);
            foreach(var window in Resources.FindObjectsOfTypeAll<TutorSettingsWindow>()) UnityEngine.Object.DestroyImmediate(window);
        }

        private static bool Overlaps(Rect a, Rect b)
        {
            return a.y + 0.5f < b.yMax && b.y + 0.5f < a.yMax && a.x + 0.5f < b.xMax && b.x + 0.5f < a.xMax;
        }

        private static string Short(string text) => text == null ? "" : text.Length <= 34 ? text : text.Substring(0, 34);

        private static object DetailsState()
        {
            var field = typeof(Lessons).GetField("details", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Lessons owns the per-step disclosure state.");
            return field.GetValue(null);
        }

        private static void ToggleDetails()
        {
            var state = DetailsState();
            state.GetType().GetMethod("Toggle", BindingFlags.Instance | BindingFlags.Public).Invoke(state, null);
        }

        private static void ToggleWalkthrough()
        {
            var state = DetailsState();
            var method = state.GetType().GetMethod("ToggleWalkthrough", BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(method, "The walkthrough disclosure has its own collapsed state.");
            method.Invoke(state, null);
        }

        private static void ResetDetails()
        {
            var state = DetailsState();
            state.GetType().GetMethod("Reset", BindingFlags.Instance | BindingFlags.Public).Invoke(state, null);
        }

        private static PropertyInfo IndependentProperty()
        {
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType("TutorStudy.TutorPractice", false);
                if(type == null) continue;
                var property = type.GetProperty("Independent", BindingFlags.Public | BindingFlags.Static);
                if(property != null && property.PropertyType == typeof(bool) && property.CanRead && property.CanWrite) return property;
            }
            return null;
        }

        private static Lessons.Pack TaskPanelPack(string id, string targetName)
        {
            return new Lessons.Pack
            {
                id = id,
                title = "Player movement task panel lesson",
                requires = "",
                steps = new[]
                {
                    new Lessons.Step
                    {
                        text = "Move the Player with PlayerMovement.Update\nPress W or the arrow keys (המקשים), then check `Input.GetAxis` in PlayerMovement.cs at Assets/Scripts/PlayerMovement.cs.\nWhy: Movement translates input into motion so the controller feels responsive.",
                        kind = "exists",
                        target = targetName,
                        hint = "Press W or the Up arrow while in Play Mode."
                    },
                    new Lessons.Step
                    {
                        text = "Explain how PlayerMovement.Update works\nDescribe the input line and the movement result in your own words.",
                        kind = "reviewCheckpoint"
                    }
                }
            };
        }

        private static void AssertContentInsidePanel(List<TutorLayoutRecord> records, TutorLayoutRecord panel, float windowWidth, float scale, bool rtl, string context)
        {
            float padding = AccessibilityLayout.TaskPanelPadding;
            int toolbarEnd = -1;
            for(int i = 0; i < records.Count; i++)
                if(records[i].Kind == "button" && ExpectedToolbarOrder.Contains(records[i].Id)) toolbarEnd = i;
            var inner = records.Skip(toolbarEnd + 1).Where(r => r != panel && r.Kind != "panel" && r.Rect.y + 0.5f >= panel.Rect.y && r.Rect.yMax <= panel.Rect.yMax + 0.5f).ToList();
            Assert.Greater(inner.Count, 2, context + " task content is rendered inside the panel");
            Assert.Greater(panel.Rect.width, 160f, context + " panel keeps a usable content column");
            Assert.LessOrEqual(panel.Rect.width, windowWidth - 24f + 1f, context + " panel stays inside the window content column");
            float contentTop = panel.Rect.y + AccessibilityLayout.TaskPanelVerticalPadding;
            float firstTop = inner.Min(r => r.Rect.y);
            float lastBottom = inner.Max(r => r.Rect.yMax);
            Assert.GreaterOrEqual(firstTop, contentTop - 1f, context + " panel applies top padding");
            Assert.LessOrEqual(lastBottom, panel.Rect.yMax - AccessibilityLayout.TaskPanelVerticalPadding + 1.5f, context + " panel applies bottom padding");
            Assert.GreaterOrEqual(panel.Rect.yMax, inner.Max(r => r.Rect.yMax) - 0.5f, context + " panel contains its content in layout flow");
            foreach(var record in inner)
            {
                Assert.GreaterOrEqual(record.Rect.x + 0.5f, panel.Rect.x + padding - 0.5f, context + " " + record.Kind + " respects horizontal panel padding: " + Short(record.Label));
                Assert.LessOrEqual(record.Rect.xMax, panel.Rect.xMax - padding + 0.5f, context + " " + record.Kind + " fits inside padded panel width: " + Short(record.Label));
                if(record.Kind != "label" && record.Kind != "status") continue;
                var source = record.Bold ? EditorStyles.boldLabel : (record.Mini ? EditorStyles.miniLabel : EditorStyles.label);
                var style = new GUIStyle(source)
                {
                    fontSize = Mathf.Max(9, Mathf.RoundToInt(record.FontSize)),
                    wordWrap = true,
                    richText = false,
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0)
                };
                float required = Mathf.Ceil(style.CalcHeight(new GUIContent(record.Text), Mathf.Max(1f, record.Rect.width)));
                Assert.GreaterOrEqual(record.Rect.height + 0.5f, required, context + " no clipped or truncated task text at scale " + scale + " rtl=" + rtl + " fontSize=" + record.FontSize + ": " + Short(record.Label));
                Assert.GreaterOrEqual(record.Rect.height, record.FontSize, context + " text rows stay at least one line tall");
            }
            for(int i = 0; i < inner.Count; i++)
            for(int j = i + 1; j < inner.Count; j++)
                if(Overlaps(inner[i].Rect, inner[j].Rect))
                    Assert.Fail(context + " task panel content overlaps: " + inner[i].Kind + " '" + Short(inner[i].Label) + "' vs " + inner[j].Kind + " '" + Short(inner[j].Label) + "'");
        }

        [Test]
        public void PendingEvidenceNextActionIsShortAndTargetsImplementationOrRuntime()
        {
            Assert.AreEqual("Finish the implementation, then check it in Play Mode with your tutor.",
                LessonTaskPresentation.PendingEvidenceNextAction(new[] {"implementation", "runtime"}, "stub", "not-verified"));
            Assert.AreEqual("Finish the implementation, then ask your tutor to recheck it.",
                LessonTaskPresentation.PendingEvidenceNextAction(new[] {"implementation"}, "stub", "verified"));
            Assert.AreEqual("Enter Play Mode and ask your tutor to run the runtime check.",
                LessonTaskPresentation.PendingEvidenceNextAction(new[] {"runtime"}, "verified", "not-verified"));
            Assert.AreEqual("Ask your tutor to check the remaining evidence.",
                LessonTaskPresentation.PendingEvidenceNextAction(Array.Empty<string>(), "verified", "verified"));
            Assert.AreEqual("Finish the implementation, then check it in Play Mode with your tutor.",
                LessonTaskPresentation.PendingEvidenceNextAction(Array.Empty<string>(), "needs-work", "not-verified"),
                "Missing evidence is inferred from evidence states when the explicit list is empty.");
            Assert.LessOrEqual(LessonTaskPresentation.PendingEvidenceNextAction(new[] {"implementation", "runtime"}, "stub", "not-verified").Length, 80,
                "The next action stays short enough to scan inside the task panel.");
        }

        [Test]
        public void KeywordCuesRetainTechnicalCuesAndOmitWalkthroughProse()
        {
            var cues = LessonTaskPresentation.KeywordCues(
                "Move the Player with PlayerMovement.Update",
                new[]
                {
                    "Press W or the arrow keys (המקשים), then check `Input.GetAxis` in PlayerMovement.cs at Assets/Scripts/PlayerMovement.cs.",
                    "Why: Movement translates input into motion so the controller feels responsive."
                },
                target: "V142Player",
                component: "CharacterController",
                alternatives: new[] {"CapsuleCollider"});

            Assert.That(cues.Length, Is.InRange(1, 6), "Keyword cues stay compact.");
            CollectionAssert.Contains(cues, "V142Player");
            CollectionAssert.Contains(cues, "CharacterController");
            CollectionAssert.Contains(cues, "CapsuleCollider");
            CollectionAssert.Contains(cues, "PlayerMovement.Update");
            CollectionAssert.Contains(cues, "Input.GetAxis");
            CollectionAssert.Contains(cues, "Assets/Scripts/PlayerMovement.cs");
            Assert.IsFalse(cues.Any(c => c.Contains("Press W") || c.Contains("arrow keys") || c.Contains("Why:") || c.Contains("controller feels")),
                "The cue line must not become a second walkthrough.");
            Assert.That(LessonTaskPresentation.KeywordCues("Review the player setup", Array.Empty<string>()), Is.Not.Empty,
                "A goal still yields a compact cue when no technical metadata is available.");
            Assert.AreEqual("Show walkthrough", LessonTaskPresentation.WalkthroughDisclosureLabel(false));
            Assert.AreEqual("Hide walkthrough", LessonTaskPresentation.WalkthroughDisclosureLabel(true));
            Assert.AreEqual("Technical evidence", LessonTaskPresentation.EvidenceDisclosureLabel(false));
            Assert.AreEqual("Hide technical evidence", LessonTaskPresentation.EvidenceDisclosureLabel(true));
        }

        [Test]
        public void WalkthroughDisclosureStateIsIndependentAndResetsWithStepOrDetailsReset()
        {
            var state = new LessonDetailsState();
            Assert.IsTrue(state.Sync("pack", 0), "The first sync establishes the current step.");
            Assert.IsFalse(state.Expanded);
            Assert.IsFalse(state.WalkthroughExpanded);
            Assert.IsTrue(state.ToggleWalkthrough());
            Assert.IsTrue(state.WalkthroughExpanded);
            Assert.IsFalse(state.Expanded, "Opening the walkthrough leaves technical evidence collapsed.");
            Assert.IsFalse(state.Sync("pack", 0), "The same step keeps the learner's disclosure choice.");
            Assert.IsTrue(state.WalkthroughExpanded);
            Assert.IsTrue(state.Toggle());
            Assert.IsTrue(state.Expanded);
            Assert.IsTrue(state.Sync("pack", 1), "A different step resets both disclosures.");
            Assert.IsFalse(state.Expanded);
            Assert.IsFalse(state.WalkthroughExpanded);
            Assert.IsTrue(state.Toggle());
            Assert.IsTrue(state.ToggleWalkthrough());
            state.Reset();
            Assert.IsFalse(state.Expanded);
            Assert.IsFalse(state.WalkthroughExpanded);
        }

        [Test]
        public void ActualIndependentPracticeShowsGoalAndCuesWithFoldableWalkthrough()
        {
            if(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphical Editor to paint actual EditorWindow layout.");
            var independent = IndependentProperty();
            if(independent == null)
                Assert.Ignore("TutorPractice.Independent is supplied by the integrator and is not present in this worktree yet.");

            string oldDev = Lessons.ActiveDeveloper;
            int oldScale = TutorLearningPanel.TextScalePercent;
            int oldDirection = TutorLearningPanel.RightToLeftOverride;
            bool oldAutoAdvance = TutorHub.AutoAdvance;
            bool oldIndependent = (bool)independent.GetValue(null);
            string dev = Unique("v142-ui-independent");
            string profile = null, tempPath = null;
            var targets = new List<GameObject>();
            DestroyStudyWindows();
            try
            {
                Lessons.UseDeveloper(dev);
                profile = Lessons.ActiveDeveloperStorage;
                tempPath = Lessons.ActiveTemporaryStorage;
                TutorHub.AutoAdvance = false;
                independent.SetValue(null, true);
                var configs = new[]
                {
                    (width: 420f, scale: 100, mode: TutorLearningPanel.DirectionRightToLeft),
                    (width: 360f, scale: 175, mode: TutorLearningPanel.DirectionLeftToRight)
                };
                foreach(var config in configs)
                {
                    string suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
                    string targetName = "V142IndependentTarget_" + suffix;
                    var target = new GameObject(targetName);
                    targets.Add(target);
                    string packId = "v142-independent-" + suffix;
                    var pack = TaskPanelPack(packId, targetName);
                    TutorLearningPanel.TextScalePercent = config.scale;
                    TutorLearningPanel.RightToLeftOverride = config.mode;
                    Lessons.SetTemporary(pack);
                    ResetDetails();
                    var activePack = Lessons.FindPack(packId);
                    var progress = Lessons.ProgressFor(activePack);
                    progress.index = 0;
                    progress.hint = false;
                    Lessons.SaveProgress();
                    bool rtl = TutorLearningPanel.RightToLeft;
                    string context = $"width={config.width} scale={config.scale} mode={config.mode} rtl={rtl}";

                    var study = StudyWindow.ShowView(true);
                    study.position = new Rect(80f, 80f, config.width, 760f);
                    RepaintNow(study);
                    var first = Records();
                    var panel = first.SingleOrDefault(r => r.Kind == "panel" && r.Id == "lesson.task");
                    Assert.IsNotNull(panel, context + " active task remains in the one task panel");
                    Assert.AreEqual(1, first.Count(r => r.Kind == "panel"), context + " only one task panel is drawn");
                    var title = "Move the Player with PlayerMovement.Update";
                    var howTo = "Press W or the arrow keys (המקשים), then check `Input.GetAxis` in PlayerMovement.cs at Assets/Scripts/PlayerMovement.cs.";
                    var why = "Movement translates input into motion so the controller feels responsive.";
                    var heading = first.SingleOrDefault(r => r.Kind == "label" && r.Label == title);
                    var cues = first.SingleOrDefault(r => r.Kind == "label" && r.Label.StartsWith("Cues: "));
                    var done = first.SingleOrDefault(r => r.Kind == "status" && r.Label.Contains("DONE"));
                    var toggle = first.SingleOrDefault(r => r.Kind == "button" && r.Id == "lessons.walkthrough-toggle");
                    Assert.IsNotNull(heading, context + " the task goal stays visible");
                    Assert.IsTrue(heading.Bold);
                    Assert.IsNotNull(cues, context + " keyword cues replace the full walkthrough");
                    Assert.IsTrue(cues.Muted, context + " cues are subordinate to the task goal");
                    Assert.That(cues.Label, Does.Contain("PlayerMovement.Update"));
                    Assert.That(cues.Label, Does.Contain("Input.GetAxis"));
                    Assert.That(cues.Label, Does.Contain("Assets/Scripts/PlayerMovement.cs"));
                    Assert.That(cues.Label, Does.Contain(targetName));
                    Assert.That(cues.Label, Does.Not.Contain("Press W"));
                    Assert.That(cues.Label, Does.Not.Contain("Why:"));
                    Assert.IsNotNull(done, context + " verification status stays visible");
                    Assert.IsNotNull(toggle, context + " walkthrough disclosure is available");
                    Assert.AreEqual("Show walkthrough", toggle.Label);
                    Assert.IsTrue(toggle.Enabled);
                    Assert.IsFalse(first.Any(r => r.Kind == "label" && r.Label == howTo), context + " detailed how-to starts hidden");
                    Assert.IsFalse(first.Any(r => r.Kind == "label" && r.Label == why), context + " why context starts hidden");
                    Assert.IsFalse(first.Any(r => r.Kind == "label" && r.Label.StartsWith("Hint:")), context + " hidden hints remain hidden");
                    Assert.IsTrue(first.IndexOf(heading) < first.IndexOf(cues) && first.IndexOf(cues) < first.IndexOf(done), context + " goal, cues and status keep reading order");
                    AssertContentInsidePanel(first, panel, config.width, config.scale, rtl, context + " independent-collapsed");
                    var toolbar = first.Where(r => r.Kind == "button" && ExpectedToolbarOrder.Contains(r.Id)).ToDictionary(r => r.Id);
                    CollectionAssert.AreEquivalent(ExpectedToolbarOrder, toolbar.Keys, context + " the fixed lesson toolbar is preserved");
                    foreach(var button in toolbar.Values)
                        Assert.Less(first.IndexOf(button), first.IndexOf(panel), context + " toolbar stays before the panel");

                    ToggleWalkthrough();
                    RepaintNow(study);
                    var expanded = Records();
                    var expandedPanel = expanded.Single(r => r.Kind == "panel" && r.Id == "lesson.task");
                    var expandedHeading = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label == title);
                    var expandedCues = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label.StartsWith("Cues: "));
                    var body = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label == howTo);
                    var whyRecord = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label == why);
                    var expandedToggle = expanded.SingleOrDefault(r => r.Kind == "button" && r.Id == "lessons.walkthrough-toggle");
                    Assert.IsNotNull(expandedHeading, context + " goal remains after disclosure");
                    Assert.IsNotNull(expandedCues, context + " cues remain after disclosure");
                    Assert.IsNotNull(body, context + " optional disclosure reveals the full walkthrough");
                    Assert.IsNotNull(whyRecord, context + " optional disclosure reveals why context");
                    Assert.IsTrue(whyRecord.Mini && whyRecord.Muted, context + " why context stays subordinate");
                    Assert.IsNotNull(expandedToggle);
                    Assert.AreEqual("Hide walkthrough", expandedToggle.Label);
                    Assert.Less(expanded.IndexOf(expandedCues), expanded.IndexOf(expandedToggle), context + " disclosure sits after key cues");
                    Assert.Less(expanded.IndexOf(expandedToggle), expanded.IndexOf(body), context + " detailed walkthrough follows the disclosure control");
                    AssertContentInsidePanel(expanded, expandedPanel, config.width, config.scale, rtl, context + " independent-expanded");
                    foreach(string id in ExpectedToolbarOrder)
                    {
                        var before = toolbar[id].Rect;
                        var after = expanded.Single(r => r.Kind == "button" && r.Id == id).Rect;
                        Assert.AreEqual(before.x, after.x, 0.01f, context + " toolbar x stays stable after disclosure " + id);
                        Assert.AreEqual(before.y, after.y, 0.01f, context + " toolbar y stays stable after disclosure " + id);
                        Assert.AreEqual(before.width, after.width, 0.01f, context + " toolbar width stays stable after disclosure " + id);
                        Assert.AreEqual(before.height, after.height, 0.01f, context + " toolbar height stays stable after disclosure " + id);
                    }

                    progress = Lessons.ProgressFor(activePack);
                    progress.index = 1;
                    progress.hint = false;
                    Lessons.SaveProgress();
                    ResetDetails();
                    RepaintNow(study);
                    var review = Records();
                    var reviewPanel = review.Single(r => r.Kind == "panel" && r.Id == "lesson.task");
                    var reviewHeading = review.SingleOrDefault(r => r.Kind == "label" && r.Label == TutorLearningPanel.ReviewInstruction(activePack, activePack.steps[1]));
                    Assert.IsNotNull(reviewHeading, context + " review goal stays visible");
                    Assert.IsTrue(review.Any(r => r.Kind == "label" && r.Label.StartsWith("Cues: ")), context + " review keeps keyword cues");
                    Assert.IsFalse(review.Any(r => r.Kind == "label" && r.Label == "Describe the input line and the movement result in your own words."), context + " review walkthrough starts hidden");
                    Assert.IsTrue(review.Any(r => r.Kind == "button" && r.Id == "lessons.walkthrough-toggle" && r.Label == "Show walkthrough"), context + " review offers walkthrough disclosure");
                    Assert.IsTrue(review.Any(r => r.Kind == "label" && r.Label == "Final step. Confirming Next finishes the lesson."), context + " final-step context remains");
                    AssertContentInsidePanel(review, reviewPanel, config.width, config.scale, rtl, context + " independent-review");
                    DestroyStudyWindows();
                }
            }
            finally
            {
                try { independent.SetValue(null, oldIndependent); } catch { }
                try { if(Lessons.ConfirmationPending || Lessons.CloseConfirmationPending) Lessons.CancelPendingUi(); } catch { }
                try { Lessons.ClearTemporary(); } catch { }
                try { Lessons.UseDeveloper(oldDev ?? ""); } catch { }
                DeleteFileSuffixes(profile);
                DeleteFileSuffixes(tempPath);
                foreach(var go in targets) if(go != null) UnityEngine.Object.DestroyImmediate(go);
                try { typeof(Lessons).GetField("scroll", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, Vector2.zero); } catch { }
                ResetDetails();
                TutorLearningPanel.TextScalePercent = oldScale;
                TutorLearningPanel.RightToLeftOverride = oldDirection;
                TutorHub.AutoAdvance = oldAutoAdvance;
                DestroyStudyWindows();
            }
        }

        [Test]
        public void ActualPendingEvidencePanelShowsShortNextActionAndCollapsibleTechnicalEvidence()
        {
            if(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphical Editor to paint actual EditorWindow layout.");
            string oldDev = Lessons.ActiveDeveloper;
            string oldEvidence = TutorLessonEvidence.StorePathOverride;
            int oldScale = TutorLearningPanel.TextScalePercent;
            int oldDirection = TutorLearningPanel.RightToLeftOverride;
            bool oldHighContrast = TutorLearningPanel.HighContrast;
            bool oldAutoAdvance = TutorHub.AutoAdvance;
            string store = TempPath("pending-evidence");
            string dev = Unique("v142-pending");
            string targetName = Unique("V142Player");
            string profile = null, tempPath = null;
            GameObject go = null;
            DestroyStudyWindows();
            try
            {
                TutorLessonEvidence.StorePathOverride = store;
                go = new GameObject(targetName);
                go.AddComponent<V141EmptyMovement>();
                Lessons.UseDeveloper(dev);
                profile = Lessons.ActiveDeveloperStorage;
                tempPath = Lessons.ActiveTemporaryStorage;
                TutorHub.AutoAdvance = false;
                string packId = Unique("v142-pending-pack");
                var pack = new Lessons.Pack
                {
                    id = packId,
                    title = "Pending evidence task panel lesson",
                    steps = new[]
                    {
                        new Lessons.Step {text = "Create the player object.", kind = "exists", target = targetName},
                        new Lessons.Step {text = "Create the movement script in the code editor.", kind = "scriptAsset", target = "Assets/TutorFixtureScripts/V141EmptyMovement.cs", value = "V141EmptyMovement"},
                        new Lessons.Step {text = "Attach the script to the player.", kind = "script", target = targetName, component = "V141EmptyMovement", value = "Assets/TutorFixtureScripts/V141EmptyMovement.cs"},
                        new Lessons.Step
                        {
                            text = "Review your player movement setup. In Play Mode test that WASD moves the player and ask your tutor to run a runtime movement check.\nWhy: Runtime behavior and an explanation show the setup works.",
                            kind = "reviewCheckpoint",
                            target = targetName
                        }
                    }
                };
                Lessons.SetTemporary(pack);
                var activePack = Lessons.FindPack(packId);
                var progress = Lessons.ProgressFor(activePack);
                progress.index = 3;
                progress.hint = false;
                Lessons.SaveProgress();
                Assert.IsTrue(Lessons.RequestReviewCheckpointConfirmation(activePack, 3));
                Assert.IsTrue(Lessons.ConfirmPendingReview());
                Assert.AreEqual(4, Lessons.ProgressFor(activePack).index, "All authored steps are finished.");
                var doneAssess = TutorTeaching.Assess(activePack.id, activePack.steps.Length - 1);
                Assert.IsTrue(doneAssess.evidencePending, "The fixture produces pending implementation and runtime evidence.");
                CollectionAssert.Contains(doneAssess.missingEvidence, "implementation");
                CollectionAssert.Contains(doneAssess.missingEvidence, "runtime");

                var configs = new[]
                {
                    (width: 420f, scale: 100, mode: TutorLearningPanel.DirectionRightToLeft, highContrast: false),
                    (width: 360f, scale: 175, mode: TutorLearningPanel.DirectionLeftToRight, highContrast: true)
                };
                foreach(var config in configs)
                {
                    TutorLearningPanel.TextScalePercent = config.scale;
                    TutorLearningPanel.RightToLeftOverride = config.mode;
                    TutorLearningPanel.HighContrast = config.highContrast;
                    ResetDetails();
                    bool rtl = TutorLearningPanel.RightToLeft;
                    string context = $"width={config.width} scale={config.scale} mode={config.mode} rtl={rtl} highContrast={config.highContrast}";
                    var study = StudyWindow.ShowView(true);
                    study.position = new Rect(80f, 80f, config.width, 760f);
                    RepaintNow(study);
                    var records = Records();
                    var panel = records.SingleOrDefault(r => r.Kind == "panel" && r.Id == "lesson.task");
                    Assert.IsNotNull(panel, context + " pending evidence stays inside the bounded task panel");
                    Assert.AreEqual(1, records.Count(r => r.Kind == "panel"), context + " only one task panel is drawn in the completed pending state");
                    var heading = records.SingleOrDefault(r => r.Kind == "label" && r.Label == "Steps finished - evidence pending");
                    Assert.IsNotNull(heading, context + " pending heading is the panel heading");
                    Assert.IsTrue(heading.Bold);
                    var nextAction = records.FirstOrDefault(r => r.Kind == "status" && r.Label.Contains("Finish the implementation") && r.Label.Contains("Play Mode"));
                    Assert.IsNotNull(nextAction, context + " short implementation and Play Mode next action is shown");
                    Assert.LessOrEqual(nextAction.Label.Length, 110, context + " next action stays short and scannable");
                    Assert.IsFalse(records.Any(r => r.Label.Contains("The setup steps are finished")), context + " the old long warning is replaced");
                    var note = records.SingleOrDefault(r => r.Kind == "label" && r.Label.Contains("Review confirmation is not gameplay proof"));
                    Assert.IsNotNull(note, context + " the evidence boundary stays visible without the full warning wall");
                    Assert.IsTrue(note.Mini && note.Muted, context + " the boundary note is subordinate to the next action");
                    Assert.IsFalse(records.Any(r => r.Kind == "label" && (r.Label.StartsWith("Expected:") || r.Label.StartsWith("Actual:") || r.Label.StartsWith("Implementation evidence:"))), context + " technical evidence starts collapsed");
                    var practice = records.SingleOrDefault(r => r.Kind == "button" && r.Id == "lessons.practice-again");
                    Assert.IsNotNull(practice, context + " practice again stays available");
                    Assert.IsTrue(records.Where(r => r.Kind == "button" && ExpectedToolbarOrder.Contains(r.Id)).Select(r => r.Id).OrderBy(x => x).SequenceEqual(ExpectedToolbarOrder.OrderBy(x => x)), context + " fixed toolbar remains present");
                    var detailsToggle = records.SingleOrDefault(r => r.Kind == "button" && r.Id == "lessons.details-toggle");
                    Assert.IsNotNull(detailsToggle, context + " technical evidence has a disclosure control");
                    Assert.AreEqual("Technical evidence", detailsToggle.Label);
                    Assert.GreaterOrEqual(detailsToggle.Rect.y, panel.Rect.yMax - 0.5f, context + " technical evidence disclosure sits below the task panel");
                    Assert.GreaterOrEqual(practice.Rect.y, panel.Rect.y, context + " completed actions stay inside the bounded panel");
                    Assert.LessOrEqual(practice.Rect.yMax, panel.Rect.yMax + 0.5f, context + " completed actions stay inside the bounded panel");
                    AssertContentInsidePanel(records, panel, config.width, config.scale, rtl, context + " pending-collapsed");

                    ToggleDetails();
                    RepaintNow(study);
                    var expanded = Records();
                    var expandedPanel = expanded.Single(r => r.Kind == "panel" && r.Id == "lesson.task");
                    Assert.IsTrue(expanded.Any(r => r.Kind == "button" && r.Id == "lessons.details-toggle" && r.Label == "Hide technical evidence"), context + " disclosure label changes when opened");
                    var expected = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label.StartsWith("Expected:"));
                    var actual = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label.StartsWith("Actual:"));
                    var implementation = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label == "Implementation evidence: " + TutorLearningPanel.EvidenceLabel(doneAssess.implementationEvidence));
                    var runtime = expanded.SingleOrDefault(r => r.Kind == "label" && r.Label == "Runtime evidence: " + TutorLearningPanel.EvidenceLabel(doneAssess.runtimeEvidence));
                    Assert.IsNotNull(expected, context + " expanded technical evidence shows expected outcome");
                    Assert.IsNotNull(actual, context + " expanded technical evidence shows actual outcome");
                    Assert.IsNotNull(implementation, context + " expanded technical evidence shows implementation evidence");
                    Assert.IsNotNull(runtime, context + " expanded technical evidence shows runtime evidence");
                    Assert.GreaterOrEqual(expected.Rect.y, expandedPanel.Rect.yMax - 0.5f, context + " technical evidence remains subordinate below the task panel");
                    Assert.That(implementation.Label, Does.Contain("Stub or empty implementation (needs work)"));
                    Assert.That(runtime.Label, Does.Contain("not-verified"));
                    DestroyStudyWindows();
                }
            }
            finally
            {
                try { if(Lessons.ConfirmationPending || Lessons.CloseConfirmationPending) Lessons.CancelPendingUi(); } catch { }
                try { Lessons.ClearTemporary(); } catch { }
                try { Lessons.UseDeveloper(oldDev ?? ""); } catch { }
                TutorLessonEvidence.StorePathOverride = oldEvidence;
                DeleteFileSuffixes(store);
                DeleteFileSuffixes(profile);
                DeleteFileSuffixes(tempPath);
                if(go != null) UnityEngine.Object.DestroyImmediate(go);
                try { typeof(Lessons).GetField("scroll", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, Vector2.zero); } catch { }
                ResetDetails();
                TutorLearningPanel.TextScalePercent = oldScale;
                TutorLearningPanel.RightToLeftOverride = oldDirection;
                TutorLearningPanel.HighContrast = oldHighContrast;
                TutorHub.AutoAdvance = oldAutoAdvance;
                DestroyStudyWindows();
            }
        }
    }
}
