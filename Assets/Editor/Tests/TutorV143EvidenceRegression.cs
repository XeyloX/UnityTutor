using NUnit.Framework;

namespace TutorStudy.Tests
{
    public sealed class TutorV143EvidenceRegression
    {
        private static TutorLessonEvidence.ScriptInspection Inspect(string members)
        {
            return TutorLessonEvidence.InspectSource("Assets/Example.cs",
                "class Example : MonoBehaviour { " + members + " }", "Example");
        }

        [TestCase("void Awake() { /* unsigned evidence: enabled = true; */ ; return; }")]
        [TestCase("void Reset() { throw new System.NotImplementedException(\"later\"); }")]
        [TestCase("void Update() => throw new global::System.NotSupportedException();")]
        [TestCase("int Calculate() => default(int);")]
        public void PlaceholderBodiesAreStubs(string members)
        {
            var result = Inspect(members);
            Assert.That(result.state, Is.EqualTo("stub"));
            Assert.That(result.stub && !result.verified, Is.True);
            Assert.That(result.emptyMethods, Is.EqualTo(result.methods));
            Assert.That(result.nonEmptyMethodCount, Is.Zero);
        }

        [TestCase("void Update() => Debug.Log($\"{Format(\"value\")}; enabled = true;\");")]
        [TestCase("void Update() { if (ready) { UnityEngine.Debug.LogWarning(Format(value)); } else System.Console.WriteLine(value); }")]
        [TestCase("void Update() { var detail = Format(value); Debug.Log(detail); }")]
        [TestCase("void Update() { Report(); } void Report() { Debug.LogError(\"pending\"); }")]
        public void LoggingOnlyBodiesRemainStubs(string members)
        {
            var result = Inspect(members);
            Assert.That(result.state, Is.EqualTo("stub"));
            Assert.That(result.implementedMethods, Is.Empty);
            Assert.That(result.summary, Does.Contain("Update").And.Contain("logging").And.Contain("Add"));
        }

        [Test]
        public void UnusedHelperDoesNotCreditEmptyLifecycle()
        {
            var result = Inspect("int total; void Update() {} public void Accumulate() { total++; }");
            Assert.That(result.state, Is.EqualTo("stub"));
            Assert.That(result.methods, Is.EqualTo(new[] {"Update", "Accumulate"}));
            Assert.That(result.emptyMethods, Is.EqualTo(new[] {"Update"}));
            Assert.That(result.implementedMethods, Does.Not.Contain("Update"));
            Assert.That(result.summary, Does.Contain("Update"));
        }

        [TestCase("void Update() { Run(); }")]
        [TestCase("void Update() => service.Apply();")]
        [TestCase("void Update() { Run(); } void Run() => Update();")]
        [TestCase("void Update() => Run(1); void Run(int value) { total += value; } int total;")]
        [TestCase("void Update() => Run(\"text\"); void Run() { total++; } int total;")]
        [TestCase("void Update() => Run(); void Run(int n = 0) {} void Run(string n = \"\") { total++; } int total;")]
        [TestCase("void Update() { void Run() { total++; } Run(); } void Run() { total++; } int total;")]
        [TestCase("void Update() { System.Action f = () => total++; } int total;")]
        [TestCase("void Update() { var total = 0; total++; } int total;")]
        [TestCase("void Update() { if (value is int local) local++; } object value;")]
        [TestCase("void Update() { for (int local = 0; local < 3; local++) { local++; } }")]
        [TestCase("static int total; static void Update() { total++; }")]
        [TestCase("void Update() {\n#if NEVER\n total++;\n#endif\n} int total;")]
        public void UnresolvedCallsAndUnsupportedCodeStayUnverified(string members)
        {
            var result = Inspect(members);
            Assert.That(result.state, Is.EqualTo("not-verified"), result.summary);
            Assert.That(result.stub || result.verified, Is.False);
            Assert.That(result.implementedMethods, Does.Not.Contain("Update"));
        }

        [TestCase("int total; void Update() => total++;")]
        [TestCase("int total; void Update() { if (ready) total += Sample(); Debug.Log(total); }")]
        [TestCase("int total; void Update() { if (!ready) return; this.Apply(); } void Apply() => AddScore(); void AddScore() { total += 1; }")]
        [TestCase("void Update() => controller.Move(direction);")]
        public void DirectAndTraceableWorkCreditLifecycleAsStaticEvidence(string members)
        {
            var result = Inspect(members);
            Assert.That(result.state, Is.EqualTo("verified"));
            Assert.That(result.verified && !result.stub, Is.True);
            Assert.That(result.implementedMethods, Does.Contain("Update"));
            Assert.That(result.summary, Does.Contain("Static").And.Contain("Update"));
        }

        [Test]
        public void StandaloneMethodCanProvideEvidenceWithoutLifecycle()
        {
            var result = Inspect("public int Scale(int value) => value * 2;");
            Assert.That(result.state, Is.EqualTo("verified"));
            Assert.That(result.implementedMethods, Is.EqualTo(new[] {"Scale"}));
        }

        [Test]
        public void EmptyOptionalHookIsNamedAlongsideMeaningfulWork()
        {
            var result = Inspect("void Start() {} int count; void Update() { count++; }");
            Assert.That(result.state, Is.EqualTo("verified"));
            Assert.That(result.emptyMethods, Is.EqualTo(new[] {"Start"}));
            Assert.That(result.implementedMethods, Is.EqualTo(new[] {"Update"}));
            Assert.That(result.summary, Does.Contain("Start").And.Contain("Update"));
        }

        [TestCase("int total; void Update() { if (false) total++; }")]
        [TestCase("int total; void Update() { if ((false)) total++; }")]
        [TestCase("int total; void Update() { return; total++; }")]
        [TestCase("int total; void Update() { if (true) { return; } total++; }")]
        public void ObviouslyUnreachableWritesDoNotCount(string members)
        {
            Assert.That(Inspect(members).verified, Is.False);
        }
    }
}
