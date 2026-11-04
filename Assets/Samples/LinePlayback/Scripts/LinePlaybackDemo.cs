using MiniYarn;
using UnityEngine;

// Line Playback Demo의 조립 — ked-presentation-runtime의 PresentationAssembler + PresentationRuntime.AttachHost 자리.
// 조립 순서와 연결은 원본을 그대로 따른다. 다른 것은 무대(MiniStage) · 대본(MiniYarn) · 화면(IMGUI) · 호스트(DemoPlaybackHost)뿐이다.
//
//   DemoScript ─ DialogueRunner(MiniYarn) ─┬─ YarnCommandBridge ─ YarnPlaybackDriver(쌓기)
//                                          └─ CustomLinePresenter ─ LinePresentationFlow ─ PlayCollected → CommandExecutor.PlaySpecs
//   PresentationScopeSession(executor, PresentationSessionContext)   ← 빨리 넘기기 · 시크 = 압축(속도 모드는 타자기만)
//   DemoPlaybackHost ─ PlaybackUnit ─ ScenePresentation              ← 재생 단위의 수명(열기 · 정지 · 루트부터 다시)
//   AdvanceInputPoller ─ DialogueAdvanceDispatcher(AdvanceGate) · PlaybackFeatureController(롤백 · 스킵 · 오토 · 속도)
//   SceneBgmController ─ MiniStage.Bgm                                ← 장면 입구에서 Hold, 줄 머리에서 Release
[DisallowMultipleComponent]
public sealed partial class LinePlaybackDemo : MonoBehaviour
{
    [Header("Script")]
    [SerializeField] private string startNode = DemoScript.NodeName;

    [Header("Playback")]
    [SerializeField] private PlaybackSettings playbackSettings = new();

    [Header("View")]
    [Tooltip("대사 글꼴. 비우면 IMGUI 기본 글꼴(OS 글꼴로 대체)을 쓴다. 한글이 네모로 보이면 한글 글꼴을 넣는다.")]
    [SerializeField] private Font dialogueFont;

    private CommandExecutor _executor;
    private PresentationScopeSession _scopeSession;

    private MiniTrace _trace;
    private MiniStage _stage;
    private MiniLifecycleAudit _audit;
    private LifecycleProbe _probe;

    private PlaybackRuntimeState _playbackState;
    private SeekState _seekState;
    private LineDisplayState _lineDisplayState;
    private RollbackHistory _rollbackHistory;
    private BacklogRecorder _backlog;

    private DialogueRunner _runner;
    private ImguiDialogueBoxView _boxView;
    private LinePresentationFlow _lineFlow;

    private DialogueAdvanceDispatcher _dispatcher;
    private AdvanceGate _gate;
    private PlaybackFeatureController _features;
    private DemoPlaybackHost _host;

    private int _playRequest;
    private string _status = "idle";

    // 빨리 넘기기 · 스킵이 메인 루틴을 기다리기 시작했다고 한 번 적었나(매 프레임 두드리므로).
    private bool _skipWaitLogged;

    private void Awake()
    {
        if (!TryGetComponent(out _executor))
            _executor = gameObject.AddComponent<CommandExecutor>();

        // 샘플 무대 · 장부 · 감사
        _trace = new MiniTrace();
        _stage = new MiniStage(_trace, this);
        _audit = new MiniLifecycleAudit(new MiniStageModel(_stage), _trace);

        _playbackState = new PlaybackRuntimeState { PlaybackSettings = playbackSettings };
        _seekState = new SeekState();
        _lineDisplayState = new LineDisplayState();
        _rollbackHistory = new RollbackHistory();
        _backlog = new BacklogRecorder();
        _dispatcher = new DialogueAdvanceDispatcher();

        var episodeSkip = new EpisodeSkipController();
        _probe = new LifecycleProbe(_stage, _trace, _audit, _rollbackHistory);

        // ── BootstrapPresentationSession ──
        _executor.Initialize(new CompositeCommandFactory(new MiniCommandFactory(_stage, _trace)));
        _scopeSession = new PresentationScopeSession(
            _executor,
            new PresentationSessionContext(_playbackState, _seekState));

        // ── BootstrapYarn ──
        _runner = gameObject.AddComponent<DialogueRunner>();
        _runner.SetContents(DemoScript.Contents);

        var playbackDriver = new YarnPlaybackDriver(_executor, _scopeSession, _probe);

        _boxView = new ImguiDialogueBoxView();
        var boxPresentation = new DialogueBoxPresentationController(new DialogueBoxCurrentState(), _boxView);

        _ = new YarnCommandBridge(_runner, playbackDriver, new MiniStageCommandParser());

        var lineBoundary = new YarnLineBoundary(_backlog, _rollbackHistory);
        var typewriter = new DemoTypewriter();
        var sceneBgm = new SceneBgmController(_stage.Bgm);

        _lineFlow = new LinePresentationFlow(
            lineBoundary,
            _lineDisplayState,
            _seekState,
            boxPresentation,
            typewriter,
            playbackDriver,
            new LineHurrySpeedController(typewriter),
            sceneBgm);

        var linePresenter = gameObject.AddComponent<CustomLinePresenter>();
        linePresenter.Initialize(_runner, _lineFlow, typewriter, _playbackState);

        // ── CreateScenePresentation ──
        var scenePresentation = new ScenePresentation(
            new YarnEpisodeNodeRunner(_runner),
            _rollbackHistory,
            linePresenter,
            sceneBgm,
            _stage,
            boxPresentation,
            _scopeSession,
            episodeSkip,
            _seekState,
            playbackDriver,
            _probe);

        // ── BootstrapPlaybackControls ──
        var autoAdvance = new AutoAdvanceScheduler();
        autoAdvance.Initialize(_playbackState, _dispatcher, () => Time.unscaledTimeAsDouble);
        typewriter.Handlers.Add(autoAdvance);

        var rapidSkip = new RapidSkipController(_dispatcher);
        episodeSkip.Initialize(_dispatcher);

        _features = new PlaybackFeatureController(
            _playbackState,
            _lineDisplayState,
            _seekState,
            typewriter,
            _backlog,
            autoAdvance,
            rapidSkip,
            episodeSkip,
            _rollbackHistory);

        _gate = new AdvanceGate(_playbackState, _seekState, _scopeSession);
        _gate.Rejected += OnAdvanceRejected;
        _dispatcher.Initialize(_gate, _runner, _lineDisplayState);

        // ── PresentationRuntime.AttachHost ──
        _host = new DemoPlaybackHost(new PlaybackUnit(scenePresentation, _backlog, _rollbackHistory));

        var inputPoller = gameObject.AddComponent<AdvanceInputPoller>();
        inputPoller.Initialize(_dispatcher, _features, _host);
    }

    private void Start() => PlayNode();

    private void Update()
    {
        // AdvanceInputPoller가 Space · Ctrl · S · A · R을 읽는다. 원본에서 메뉴가 하는 둘만 여기서.
        if (Input.GetKeyDown(KeyCode.K))
            RequestSkip();

        if (Input.GetKeyDown(KeyCode.Escape))
            Exit();

        CommandRunScope scope = _scopeSession.CurrentScope;

        if (_skipWaitLogged && (scope == null || !scope.CommandIsPlaying))
            _skipWaitLogged = false;

        _probe.Tick();
    }

    private void OnDestroy()
    {
        if (_gate != null)
            _gate.Rejected -= OnAdvanceRejected;
    }

    // ───────────────────────────── 재생 호스트 ─────────────────────────────

    private async void PlayNode()
    {
        int request = ++_playRequest;
        _status = "playing";

        bool completed = await _host.PlayAsync(startNode);

        if (request == _playRequest)
            _status = completed ? "node complete" : "exited";
    }

    // 원본 AdvanceInputPoller.PollFeatureToggles의 롤백과 같은 순서 — 표적을 정한 뒤 호스트가 루트부터 다시 돈다.
    private async void RequestRollback()
    {
        if (!_host.IsRunning)
            return;

        if (!_features.RequestRollbackOneStep())
        {
            _trace.Write("rollback refused - no earlier line, or a seek is already running");
            return;
        }

        _trace.Write("rollback - target picked, replaying from the root");
        await _host.RequestReplayAsync();
    }

    private async void RequestBacklogJump(DialogueLogEntry entry)
    {
        if (!_host.IsRunning || !_features.RequestBacklogJump(entry))
            return;

        _trace.Write($"backlog jump - replaying from the root to {entry.lineId}");
        await _host.RequestReplayAsync();
    }

    private void RequestSkip()
    {
        _trace.Write(_features.RequestSkipCurrentEpisode()
            ? "episode skip - advancing every line until the node ends (step boundaries, no compression)"
            : "episode skip refused - seek active or node not running");
    }

    private async void Exit()
    {
        if (!_host.IsRunning)
            return;

        _trace.Write("exit - DemoPlaybackHost.ExitAsync");
        await _host.ExitAsync();
    }

    private bool _restarting;

    private async void Restart()
    {
        if (_restarting)
            return;

        _restarting = true;

        try
        {
            if (_host.IsRunning)
                await _host.ExitAsync();

            while (_host.IsRunning)
                await YarnTask.Yield();

            _audit.ResetAll();
            _stage.ResetCounters();
            PlayNode();
        }
        finally
        {
            _restarting = false;
        }
    }

    private void OnAdvanceRejected(AdvanceRequestKind kind, string reason)
    {
        // 사람의 요청은 그대로 적는다.
        if (kind == AdvanceRequestKind.User)
        {
            if (reason == "cps_node_busy" || reason == "seek_active")
                _trace.Write($"advance refused - {reason}");

            return;
        }

        // 빨리 넘기기 · 스킵은 매 프레임 두드린다 — 메인 루틴을 기다리기 시작할 때 한 번만.
        if (kind == AdvanceRequestKind.RapidSkip && reason == "cps_node_busy" && !_skipWaitLogged)
        {
            _skipWaitLogged = true;
            _trace.Write("rapid skip / skip waits - main routine busy (cps_node_busy)");
        }
    }
}
