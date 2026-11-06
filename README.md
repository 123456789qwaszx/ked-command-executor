# ked-command-executor

> 연출 커맨드 하나의 **수명**을 돌리는 실행기. 커맨드가 무엇을 하는지(무대)도, 누가 언제 시키는지(재생)도 모른다.

원본은 [ked-presentation-runtime](https://github.com/123456789qwaszx/ked-presentation-runtime)이다. 이 저장소는 그중 **실행기**만 따로 보이려고 떼어 둔 분리본이다 —
무대는 [ked-stage-runtime](https://github.com/123456789qwaszx/ked-stage-runtime)에 같은 식으로 떼어 두었다. 가른 근거는 원본의 `docs/PLAN_stage-seam.md`에 있다.

## 무엇이 있나

`Assets/Ked.CommandExecutor/` — 어셈블리 `Ked.CommandExecutor` (참조: `DOTween.Modules`)

| | 무엇 |
|---|---|
| `Base/` | `CommandBase`(스텝 수명 기본) · `ClaimTweenCommandBase`(ResolveRefs → ClaimTarget → 트윈 → Commit / Skip / 스텝 경계 가속) · 확정 때 함께 풀 예약(`CommitReleases`) · `CommandSpecBase` · `INodeCommandFactory` |
| `Execution/` | `CommandExecutor`(MonoBehaviour 호스트) · `SequencePlayer` · `ISequenceCommand` · `SkipPolicy` · 포트(`CommandRuntimePorts.cs` — `ICommandPacePolicy` 하나) |
| 루트 | `CommandRunScope`(스텝 수명 · 취소 · 압축) · `LifetimeScope` · `PresentationScopeSession` · `CompositeCommandFactory` |

## 무엇을 모르나

- **무대를 모른다.** 리그·배경·cast·shot 타입이 여기 없다. 무대가 필요한 커맨드는 생성자로 받는다 — 팩토리가 넘긴다.
- **재생을 모른다.** 자동·속도·빨리 넘기기·시크 같은 VN 깃발이 없다. 실행기가 재생에게 묻는 것은 `ICommandPacePolicy` 하나뿐이다 — 실행을 **압축**할지(트윈을 즉시 확정). 연출을 빠르게 하는 시간 배율은 없다 — 속도 올리기는 재생이 타자기에서만 한다.
- **Yarn을 모른다.** 대본 문법은 무대의 `StageCommandParser`가 안다.

밖에 요구할 것이 생기면 `Execution/CommandRuntimePorts.cs`에 인터페이스를 두고, 구현은 바깥이 갖는다. 지금은 `ICommandPacePolicy` 하나다 — 신호 · 시간 · 입력 · 테마 포트와 런 수명은 2026-11-03에 걷었다(쓰는 곳이 없었다).

## 어떻게 쓰나

1. `CommandSpecBase`를 상속한 스펙과, `CommandBase`(또는 `ClaimTweenCommandBase`)를 상속한 커맨드를 만든다.
2. `INodeCommandFactory`로 스펙 → 커맨드를 잇고, `CompositeCommandFactory`로 묶어 `CommandExecutor.Initialize`에 준다.
3. `PresentationScopeSession.Start()`로 `CommandRunScope`를 열고, `CommandExecutor.PlaySpecs(specs, scope)`로 돌린다. 줄 경계에서 `scope.CleanupStep`, 세션 끝에 `Session.End()`.

## 샘플

[Line Playback Demo](Assets/Samples/LinePlayback/README.md) — `Assets/Samples/LinePlayback/Scenes/LinePlaybackDemo.unity`

`ked-presentation-runtime`의 재생 계층(`Playback/` — `CustomLinePresenter` · `LinePresentationFlow` · `YarnPlaybackDriver` · `YarnCommandBridge` · 재생 제어 · 재생 단위)을
구조 그대로 옮겨, 최소한의 Yarn 흉내(`MiniYarn`) 위에서 노드 하나를 돌린다(호스트는 예제 전용 `DemoPlaybackHost`). 명령은 쌓였다가 다음 줄에서 한 스텝으로 재생되고,
롤백 · 빨리 넘기기 · 스킵 · 종료 속에서 스텝 경계마다 무대를 순수 모델과 맞춰 본다. BGM은 장면 안에서 완결되고(Hold / Release), 속도 모드는 타자기만 빠르게 한다.

실행기의 공개 API만 쓴다(어셈블리 `LinePlayback.Sample` → `Ked.CommandExecutor`). 예제는 이 저장소에만 있다 — 원본의 재생 계층을 옮겨 온 미니어처다.

## 원본과의 관계

패키지가 아니다. `Assets/Ked.CommandExecutor/`는 원본(ked-presentation-runtime)의 같은 폴더를 `.meta`까지 같은 한 벌로 따라간다.
스크립트 GUID가 같아야 씬·프리팹의 `CommandExecutor` 참조가 이어진다. 고치는 곳은 원본이고, 고친 뒤 이쪽을 맞춘다.
지금 어느 판인지는 원본의 `Assets/Ked.CommandExecutor/Documentation~/vendoring.md`에 적는다.

## 의존

- Unity `6000.3.16f1` (`ProjectSettings/ProjectVersion.txt`)
- DOTween (`Assets/Plugins/Demigiant/`, `DOTween.Modules.asmdef` 포함 — DOTween을 업데이트하면 이 asmdef가 지워질 수 있다. DOTween 유틸리티 패널의 "Create ASMDEF"로 같은 이름으로 다시 만든다)
