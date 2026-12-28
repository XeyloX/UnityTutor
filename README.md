# Unity Tutor

**C# · Unity Editor · Node.js · Model Context Protocol**

Unity Tutor lets learners follow a lesson inside the Unity Editor while an AI assistant works with the context of their own project. A learner can try a change, inspect the result and use runtime checks to see what still needs work.

## How it fits together

- [Study window](Assets/Editor/TutorStudy/StudyWindow.cs) displays the lesson alongside the project.
- [Lesson drafts](Assets/Editor/TutorStudy/TutorLessonDrafts.cs) inspect project files to build project-specific starting points.
- [MCP server](TutorTools/tutor-mcp.mjs) exposes tutoring tools to compatible assistants through the [local bridge](TutorTools/bridge.mjs).

[Teaching guide](docs/tutor-teaching-guide.md) · [Gameplay verification](docs/tutor-gameplay-verification.md) · [Limitations](docs/tutor-known-limitations.md)

## Development environment

Standalone development project for com.tutorstudy.editor. Open this folder with Unity 6000.3.28f1. The development test project includes Cinemachine and the Unity Test Framework. Consumers only need the package.

## Install v1.41.0

Download TutorTools/Releases/com.tutorstudy.editor-1.41.0.tgz and use Package Manager > Install package from tarball in a clean project. Keep the archive in a stable location outside Assets. Avoid combining the package with an embedded copy of TutorStudy.

SHA-256 bfcd7fffd7fb5903f4b874cd5542ab7ddee102de3acd01d577ac06da3db6ad4c

## Develop and verify

- Edit Assets/Editor/TutorStudy and TutorTools. Run node TutorTools/package.mjs from the repository root with Node 24. Output goes to Library/UnityTutor.
- Run the EditMode suite from Test Runner. Run TutorTools/test-*-offline.mjs individually with Node and the .NET SDK.
- For distribution, compare the rebuilt archive hash to the pinned release and import it in a separate empty project.
- For MCP setup see docs/tutor-mcp.md. Keep learner state, trust data and local configuration outside version control.

## Origin

Extracted from XeyloX/PortalKeepers at 55b0cddd03acb3a4e6b30b20d3c33cc9ba14cf8b. Earlier history and older archives remain upstream. The release manifest, historical audits and legacy integration scripts may refer to that repository, its fixtures and prior releases. They are not standalone acceptance results. Game scenes, the adapter and curriculum remain with the game.

Run node TutorTools/verify-141.mjs to reproduce the pinned archive and run five offline suites. Run Unity EditMode tests with graphics enabled. The test project includes a minimal scene, prefab, input asset, practice deck and lesson fixtures. These do not ship in the archive. Ten checklist tests and two legacy movement/queue tests require the original consumer host and are skipped here. Test them in the original host before changing that integration.
