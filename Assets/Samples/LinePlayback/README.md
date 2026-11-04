# Line Playback Demo

> `ked-presentation-runtime`의 대사 재생 계층을 **구조 그대로** 옮겨, Yarn 대본이 명령과 줄을 내놓을 때 실행기의 생명주기가
> 롤백 · 빨리 넘기기 · 스킵 · 종료 속에서도 맞는지 매 줄 검사하며 보여 주는 샘플. 2026-11-04 정본(`Ked.Presentation/Playback/`)에 다시 맞췄다.

## 핵심 — 명령은 그 자리에서 실행되지 않는다

Yarn은 대본을 위에서부터 걸으며 `<<명령>>`과 대사 줄을 차례로 내놓는다. 이 구조는 명령을 즉시 실행하지 않는다.

```
<<place_center s1 bust 72fr>>   ─┐ YarnCommandBridge → 무대 파서 → 스펙 → YarnPlaybackDriver.Enqueue (쌓기만)
<<face s1 smile>>               ─┘ 러너에게는 즉시 끝난 명령 — 다음 내용으로 간다
하린: ...                        ── CustomLinePresenter.RunLineAsync → LinePresentationFlow.RunAsync
                                     LineReceived → 시크 판정 · 기록 정책 · 넘김 정책(Resolved)
                                     → 기록(백로그 · 롤백 좌표) → 표적 줄이면 시크 끝
                                     → _playbackDriver.PlayCollected()   ← 여기서 쌓인 명령 전부가 이 줄의 스텝 하나로 재생
                                     → 장면 BGM 맞추기(SettleAfterLineHead) → 대사창 → 타자기 → 넘김 대기
```

그래서 **줄 하나 = 스텝 하나**다. 다음 줄의 `PlayCollected`가 `CommandExecutor.PlaySpecs`를 부르는 순간, 앞 줄의 배경 명령은
`CleanupStep(Finish)`로 정리되고 새 줄의 명령이 진입한다. 앞 줄의 메인 루틴(기다리는 명령)이 아직 돌면 관문(`AdvanceGate`)이
어떤 넘기기든 거절한다 — 두 스텝이 나란히 돌지 않는다. 롤백은 무대를 되돌리지 않는다 — 루트부터 다시 달리며, 표적 전 줄은
보이지 않고(`SeekPassThrough`) 그 명령들은 압축으로 최종 상태에 선다. 표적 줄에서는 시크가 먼저 끝나 그 줄의 명령이 보통으로 돈다.

## 돌리기

`Scenes/LinePlaybackDemo.unity`를 열고 Play. 재생할 내용은 대본 파일이 아니라 코드(`Scripts/DemoScript.cs`)에 있다 —
한 묶음이 **명령 넷 + 대사 한 줄**이다.

```csharp
Cmd("place_center s1 bust 72fr"),
Cmd("place_right s2 bust 0fr"),
Cmd("fade_in s2 14fr"),
Cmd("face s2 smile"),
Say("l02", "시구레", "하린이 3초 동안 걸어가요. ..."),
```

| 키 / 버튼 | 원본에서 맡는 곳 | 하는 일 |
|---|---|---|
| `Space` Advance | `DialogueAdvanceDispatcher` · `AdvanceGate` | 다 안 보였으면 서두르기(타자기만 가속), 다 보였으면 다음 줄. 메인 루틴이 도는 동안은 거절(`cps_node_busy`) |
| `Ctrl`(누르는 동안) Rapid skip | `RapidSkipController` | 빨리 넘기기 — **압축**(`PresentationSessionContext`). 도는 pause는 그 자리에서 끝나고, 관문은 메인 루틴이 끝난 뒤 다음 줄을 연다 |
| `S` Speed | `PlaybackFeatureController` | 속도 모드 — 타자기만 빠르게, 대사창 전환은 즉시(Cut). **명령 길이는 그대로**다 |
| `A` Auto | `AutoAdvanceScheduler` | 자동 진행 |
| `K` Skip | `EpisodeSkipController` | 노드 끝까지 — 압축이 **아니다**. 대기 명령은 끝까지 기다리고, 배경 명령은 스텝 경계가 Finish로 끝낸다 |
| `R` Rollback | `PlaybackFeatureController.RequestRollbackOneStep` → `IPlaybackHost.RequestReplayAsync` | 한 줄 되감기 — 정지 → 루트부터 다시 → 시크 |
| BACKLOG jump | `PlaybackFeatureController.RequestBacklogJump` | 백로그의 그 줄로 되감기 |
| `Esc` Exit | `IPlaybackHost.ExitAsync` | 재생 종료(`Stop(CleanupPolicy.Cancel)`). 무대는 멈춘 자리에 남고, BGM은 다음 장면 입구까지 흐른다 |
| Restart | — | 처음부터. 감사 결과도 지운다. 같은 곡이면 BGM은 끊기지 않는다 |

호스트는 `Scripts/DemoPlaybackHost.cs`다. 정본은 노드 단위 호스트를 걷었다(재생은 언제나 챕터 → 장면 → 에피소드).
이 샘플엔 진행 층이 없어, 노드 하나를 재생 단위로 쥐는 작은 호스트를 재생 계층 미러(`Scripts/Playback/`) 밖에 둔다.

## 묶음마다 지나가는 상황

| 줄 | 명령 넷 | 상황 |
|---|---|---|
| l01 | `bgm` · `place_left` · `fade_in` · `24fr` | 줄 앞머리 명령 넷이 한 스텝으로. 대기 명령(`24fr`)이 끝날 때까지 넘기기 거절. BGM은 줄 머리가 다 돈 뒤 맞춘다(Release) |
| l02 | `place_center 72fr` · `place_right` · `fade_in` · `face` | 3초짜리 **배경** 명령 — 다 가기 전에 넘기면 다음 줄의 스텝 경계가 Finish로 끝낸다. BGM은 무대의 플레이어가 흘리므로 스텝 경계와 무관하다 |
| l03 | `face` · `place_left 36fr wait` · `fade_in` · `place_center` | **기다리는** 명령. 여기서 `R` → 루트부터 다시, l01은 압축으로 지나가고 표적 l02의 명령은 보통으로 돈다. 같은 곡이라 BGM은 끊기지 않는다 |
| l04 | `fade_out` · `face` · `pause 3` · `face` | pause가 도는 동안 `Ctrl` → 그 자리에서 끝나고 남은 `face`는 압축으로 선다. `K` → pause가 끝날 때까지 기다린다. 아래 "닫힌 틈" |
| l05 | `face` · `face` · `place_right` · `12fr` | 감사 결과 확인 |
| l06 | `fade_out` · `fade_out` · `stop_bgm` · `24fr` | `#boxhide #auto` — 대사창 없이 퇴장 연출, 다 보이면 입력 없이 넘어가 노드가 끝난다 |

## 오른쪽 패널

- **LINE** — `LinePresentationFlow.CurrentPhase`를 정상 경로(`Received → Resolved → Entered → VisualRun → Surface → TypeReady → Typed → Displayed → Waiting → Completed`) 위에 칠한다. 시크 줄은 `SeekPassThrough`, 롤백 · 종료로 무너진 줄은 `Stale`
- **SCOPE** — 세션 번호, 스텝(=줄), 메인 루틴(`CommandIsPlaying`), 압축 · 시크 · 속도 모드
- **COMMANDS** — 이 스텝의 명령과 아직 살아 있는 명령. 수명(`Wait` · `Step`)과 상태
- **AUDIT** — 스텝 경계마다(`YarnPlaybackDriver.PlayCollected` → `LifecycleProbe`)
  - `settled == model` — 앞 스텝을 Finish로 정리한 무대 == 명령을 시간 없이 접은 순수 모델(`MiniStageModel`, 원본의 Core · 등가성 하네스 자리). BGM은 의도(흘러야 할 곡)를 비교한다
  - `replay == first` — 롤백 · 다시 시작으로 같은 줄을 다시 지났을 때 처음 본 무대와 같은가
  - `overlap` · `late write` · `stale write` — 겹친 스텝, 지나간 스텝의 쓰기, 끝난 세션의 쓰기
- **BACKLOG** — 백로그와 백점프

STAGE의 `BGM` 줄은 지금 흐르는 곡과 볼륨이다. `(held)`는 장면 입구(Hold)에서 줄 머리(Release)까지 — 그동안 들어온 곡은 의도로만 쌓인다.

## 무엇을 옮겼나

`Scripts/Playback/` 아래는 원본 폴더 구조와 이름을 그대로 쓴다. 각 파일 머리에 원본과 **다른 곳**만 적어 두었다(같은 파일은 적지 않았다).

| 폴더 | 옮긴 것 | 원본과 다른 곳 |
|---|---|---|
| `DialoguePresenter/Line/` | `CustomLinePresenter` · `LinePresentationFlow` · `LinePresentationPhase` · `LinePresentationContext` · `LinePresentationRun` · `LineDisplayState` · `SeekState` · `LineAdvancePolicy` · `LineRecordPolicy` · `LineAdvanceTag` · `YarnLineBoundary` · `ISeekStateQuery` | `TMP_Text` → `DialogueTextView`, `EllipsisBreathTypewriter` → `DemoTypewriter`(같은 약속: 서두르기 = 이 줄 끝까지 가속, hard cancel = 즉시 멈춤). 보이스 없음. `[샘플]` `CurrentPhase` |
| `DialoguePresenter/Box/` · `Box/Parser/` | `DialogueBoxPresentationController` · 상태 · 뷰 계약 · 태그 파서 넷 | 화자 정책 · 표면 레이아웃(`surface_layout`) 없음. 뷰는 IMGUI(`ImguiDialogueBoxView`) |
| `YarnBridge/` | `YarnPlaybackDriver` · `YarnCommandBridge`(`CommandBridge.cs`) | 브리지는 명령별 등록 표 없이 `Forward` 하나로 받는다. 드라이버에 `[샘플]` 관측점, `LineHeadPlayed` · `Collected` 없음 |
| `FeatureController/` | `PlaybackFeatureController` · `AdvanceGate` · `DialogueAdvanceDispatcher` · `RapidSkipController` · `EpisodeSkipController` · `AutoAdvanceScheduler` · `LineHurrySpeedController` · `SceneBgmController` · `AdvanceInputPoller` · `AdvanceInputBindings` · `PlaybackRuntimeState` · `PlaybackSettings` | 선택 기록 · 보이스 없음. `BgmPlayer` → `MiniBgmPlayer`. `AdvanceGate`에 `[샘플]` 거절 알림 |
| `Memory/` | `RollbackHistory` · `BacklogRecorder` | 저장 복원 · 보이스 키 없음 |
| `Host/` | `PlaybackUnit` · `ScenePresentation` · `IPlaybackStage` · `IPlaybackHost` · `YarnEpisodeNodeRunner` · `PresentationSessionContext` | 이어하기 · 진행 호스트용 표면 · 화면 전환 · 샷 · 블러 · 화면 효과 · 무대 마스크 · 보이스/효과음 없음. `ScenePresentation`에 `[샘플]` 관측점 |

들이지 않은 것: 선택지(`Options/` · `ChoiceHistory`), 저장(`PlaybackMemory` · `PresentationMemory` · `PresentationResumePoint` · `BacklogForkPoints` · `LineTarget`),
보이스(`LineVoiceController`), `StageEquivalenceHarness`(순수 모델이 그 자리), `PresentationRuntime` · `IPresentationView`(조립은 `LinePlaybackDemo`가), 화면 효과 · 블러 · 샷 · 무대 마스크.

그 아래를 받치는 것:

- `Scripts/MiniYarn/` — **Yarn Spinner의 최소 흉내.**
  - `DialogueRunner` — `DemoScript`의 내용을 차례로 건넨다. 명령은 브리지에 넘기고 바로 다음으로, 대사는 줄마다 다음 줄 · 서두르기 토큰을 만들어 프레젠터가 끝낼 때까지 기다린다. `Stop`은 대화를 취소하고 프레젠터의 `OnDialogueCompleteAsync`를 거쳐 돌아온다. 원본이 쓰는 표면(`StartDialogue` · `Stop` · `DialogueTask` · `IsDialogueRunning` · `RequestNextLine` · `RequestHurryUpLine`)만 있다.
  - `LineCancellationToken`(서두르기 토큰이 다음 줄 토큰에 묶인다) · `LocalizedLine` · `DialoguePresenterBase`
  - `YarnTask` — Task 위의 awaitable. 옮겨 온 코드의 `async YarnTask`가 그대로 컴파일되도록 메서드 빌더를 붙였다.
- `Scripts/Stage/` — 무대 흉내(`MiniStage` — 슬롯 셋 + BGM 플레이어, 모든 쓰기의 출처를 검사), `MiniBgmPlayer`(`BgmPlayer` 흉내 — 곡 키 · 볼륨 · 의도, `Hold` / `Release`),
  무대 파서(`MiniStageCommandParser` — `StageCommandParser` 자리, `14fr` · `2s` 시간 토큰), 순수 모델(`MiniStageModel`).
- `Scripts/Commands/` — 커맨드. `MiniCommandBase`의 세 문(`ExecuteInner` · `OnSkip` · `OnStepLifetimeFinished`)이 같은 최종 상태에 닿는다.
  `pause`는 원본 `WaitCommand`처럼 기다리는 도중 압축이 켜지면 그 자리에서 끝난다. BGM 둘(`MiniBgmCommand` · `MiniStopBgmCommand`)은 보통 스텝 커맨드다 — 곡을 정하기만 하고, 소리는 플레이어가 흘린다.
- `Scripts/Diagnostics/` — 장부 · 감사 · `LifecycleProbe`.

어셈블리 `LinePlayback.Sample`은 `Ked.CommandExecutor`만 참조한다. Yarn Spinner · DOTween · TextMeshPro를 쓰지 않는다.

## 닫힌 틈 — l04

10-29에 옮길 때는 빨리 넘기기 · 스킵이 관문의 "메인 루틴이 바쁨" 검사를 건너뛰어, l04의 `pause 3`이 도는 중에 다음 줄이 열렸다
(`overlap` +1, 진입 못 한 `face s3 surprised`가 뒤 줄에 늦게 써서 `late write` +1, 두 줄 다 `settled == model` FAIL). 정본은 이것을 세 곳에서 닫았다.

1. `AdvanceGate`가 빨리 넘기기도 막는다 — 앞 줄의 메인 루틴이 끝나기 전에는 어떤 넘기기도 다음 줄을 열지 않는다. `PlaySpecs`는 여전히 앞 메인 루틴을 멈추지 않으므로, 관문이 그 약속을 쥔다.
2. 압축이 켜지면 기다리던 pause가 그 자리에서 끝난다(`WaitCommand` → `MiniPauseCommand`). 남은 명령은 `OnSkip`으로 최종 상태에 서고, 빨리 넘기기의 기다림은 한 프레임이다. 스킵(`K`)은 압축이 아니어서 pause가 끝날 때까지 기다린다.
3. 실행기의 `RunNode`는 마지막 스텝의 실행일 때만 토큰 · `CommandIsPlaying`을 되돌린다 — 늦게 끝난 앞 스텝이 지금 스텝의 표시를 덮지 않는다.

그래서 l04에서 `Ctrl` · `K`를 눌러도 `overlap` · `late write`는 0, `settled == model`은 ok여야 한다. 감사는 그대로 돌아, 다시 열리면 잡는다.

## 알아 둘 것

- 속도 모드와 서두르기는 연출을 빠르게 하지 않는다(2026-11-03 소유자 결정) — 타자기만 빨라진다. 연출은 줄 넘김(스텝 경계)에서 확정된다.
- BGM은 장면 안에서 완결된다 — 장면을 열 때(열기 · 되감기 · 다시 시작) 의도를 무음으로 비우고, 압축이 아닌 줄의 머리 명령이 다 돈 뒤 의도에 맞춘다. 같은 곡이면 끊지 않는다.
- 화면은 IMGUI다. 대사는 기본 글꼴(OS 글꼴 대체)로 그린다. 한글이 네모로 보이면 `LinePlaybackDemo`의 **Dialogue Font**에 한글 글꼴을 넣는다.
- 입력은 `UnityEngine.Input`을 쓴다(원본 `AdvanceInputBindings`와 같다. 프로젝트 설정 Active Input Handling = Both).
- `YarnTask`의 이어짐은 Unity 메인 스레드(동기화 컨텍스트)로 돌아온다. 원본 코드의 "스택 탈출용 양보"(`CustomLinePresenter.OnDialogueCompleteAsync`, `YarnEpisodeNodeRunner`)는 그대로 두었다.
- 선택지 · 변수 · jump는 다루지 않는다 — 이 샘플은 명령과 줄의 생명주기만 본다.
