## Implementation
- [x] Separate connector-bound content inspection from unknown token cost.
- [x] Admit validated inline user images in new and stored context without weakening opaque-state guards.
- [x] Add regression coverage for classification, budget, first turn and continued Sub2Api history.
- [x] Compile affected projects and record verification limits.
- [x] Prepare coherent DLL delivery and verify consumer integration.

## Verification — 2026-11-17

Local restore from C:/Users/Spike/.nuget/packages, GeneratePackageOnBuild=false. Debug compile of AgentBridge.Tests and AgentBridge.Sub2Api.Tests: zero warnings/errors. Isolated tests: **590 core + 407 Sub2Api passed, zero failed/skipped**. Actual BPE, local HTTP handlers and version-aware in-memory storage; no live HTTP, database, host or processes from tests.

Commands (cwd agent-bridge):

```powershell
dotnet restore tests/AgentBridge.Tests/AgentBridge.Tests.csproj --source C:/Users/Spike/.nuget/packages -p:NuGetAudit=false -p:GeneratePackageOnBuild=false --artifacts-path D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos -p:BaseOutputPath=D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos/bin/
dotnet build tests/AgentBridge.Tests/AgentBridge.Tests.csproj -c Debug --no-restore -p:GeneratePackageOnBuild=false --artifacts-path D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos -p:BaseOutputPath=D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos/bin/
dotnet test --project tests/AgentBridge.Tests/AgentBridge.Tests.csproj -c Debug --no-build --no-restore -p:GeneratePackageOnBuild=false -p:ArtifactsPath=D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos -p:BaseOutputPath=D:/Media/User/source/repos/agent-bridge/artifacts/conversation-photos/bin/ --no-progress
```

The same commands with tests/AgentBridge.Sub2Api.Tests/AgentBridge.Sub2Api.Tests.csproj built and tested the transport suite. Explicitly authorized `pwsh -NoProfile -File D:/Media/User/source/repos/agent-bridge/tests/Delivery/Build/Prepare-DeliveryTests.ps1` built six Release SDK variants, coherent DLL/NuGet and shared bundles. PostgreSQL manifest SHA256: f2f53e95e24e1a031b03c7d24009bbc7949b21eeec697f77dde58e6d4354890c, source fingerprint f5ab1132f8e1eee5a9b7bacb17cf5c0b2f22c29699c05b541b075c8f2c3306d2. All 24 entries verified before/after copying into TelegramCodexRelayBot; previous bundle preserved in its artifacts/conversation-photos/previous-agentbridge. Actual binary consumer suite: **200 passed, zero failed/skipped**.

No schema/migration changes, configuration changes, Git, bot hosting, live Telegram/upstream, database, Docker or deployment. Linux variants are build evidence only. Changes remain active; live vision capability and production persistence are not certified by these tests.

Explicitly authorized strict OpenSpec validation: `& 'D:/Media/User/AppData/npm/openspec.ps1' validate support-inline-user-images --strict` — valid (exit 0), telemetry disabled. Main normative requirements and current tokenizer/context documentation are synchronized. Encoding checks found no U+FFFD, mojibake or four-question-mark sequences. New source responsibilities are separate small files; homogeneous application ports remain together. No changed production source exceeds 20,000 bytes.
