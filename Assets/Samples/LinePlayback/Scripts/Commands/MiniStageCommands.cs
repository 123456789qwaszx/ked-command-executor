using UnityEngine;

// 무대 상태를 바꾸는 커맨드들. 모양은 MiniCommandBase가 갖고, 여기는 "무엇을 쓰는가"만 있다.
// 각 Commit은 MiniStageModel.Apply와 같은 최종 상태를 쓴다 — 둘이 어긋나면 감사가 잡는다.

public sealed class MiniPlaceCommand : MiniCommandBase
{
    private readonly MiniStage.Slot _target;
    private readonly float _x;
    private readonly float _duration;
    private float _fromX;

    public MiniPlaceCommand(MiniStage stage, MiniStage.Slot target, float x, MiniPlaceSpec spec, MiniTrace.Entry trace)
        : base(stage, spec.wait, trace)
    {
        _target = target;
        _x = x;
        _duration = spec.duration;
    }

    protected override float Duration => _duration;

    protected override void Begin() => _fromX = _target.X;

    protected override void Apply(float t) => Write(() => _target.X = Mathf.Lerp(_fromX, _x, Mathf.SmoothStep(0f, 1f, t)));

    protected override void Commit() => Write(() => _target.X = _x);
}

public sealed class MiniFadeCommand : MiniCommandBase
{
    private readonly MiniStage.Slot _target;
    private readonly float _alpha;
    private readonly float _duration;
    private float _fromAlpha;

    public MiniFadeCommand(MiniStage stage, MiniStage.Slot target, MiniFadeSpec spec, MiniTrace.Entry trace)
        : base(stage, spec.wait, trace)
    {
        _target = target;
        _alpha = spec.alpha;
        _duration = spec.duration;
    }

    protected override float Duration => _duration;

    protected override void Begin() => _fromAlpha = _target.Alpha;

    protected override void Apply(float t) => Write(() => _target.Alpha = Mathf.Lerp(_fromAlpha, _alpha, t));

    protected override void Commit() => Write(() => _target.Alpha = _alpha);
}

public sealed class MiniFaceCommand : MiniCommandBase
{
    private readonly MiniStage.Slot _target;
    private readonly string _face;

    public MiniFaceCommand(MiniStage stage, MiniStage.Slot target, MiniFaceSpec spec, MiniTrace.Entry trace)
        : base(stage, spec.wait, trace)
    {
        _target = target;
        _face = spec.face;
    }

    protected override float Duration => 0f;

    protected override void Commit() => Write(() => _target.Face = _face);
}

// 원본 WaitCommand 자리. 무대를 바꾸지 않고 시간만 든다. 언제나 기다리는 명령이라 메인 루틴을 붙든다 —
// 그동안 넘기기(사람 · 자동 · 빨리 넘기기 · 스킵)는 AdvanceGate가 거절한다(cps_node_busy).
// 압축이 켜지면 진입 전이면 OnSkip으로, 기다리는 도중이면 그 자리에서 끝난다 — 그래서 빨리 넘기기의 기다림은 한 프레임이다.
public sealed class MiniPauseCommand : MiniCommandBase
{
    private readonly float _seconds;

    public MiniPauseCommand(MiniStage stage, MiniPauseSpec spec, MiniTrace.Entry trace)
        : base(stage, wait: true, trace)
    {
        _seconds = spec.seconds;
    }

    protected override float Duration => _seconds;

    protected override bool EndsWhenCompressed => true;

    protected override void Commit() { }
}
