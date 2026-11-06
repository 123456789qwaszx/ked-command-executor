using System.Collections;

// BGM 커맨드 — 원본 PlayBgmCommand · StopBgmCommand 자리. 보통 스텝 커맨드다:
// 곡을 정하기만 하고(무대의 MiniBgmPlayer), 소리는 플레이어가 흘린다 — 스텝 경계와 무관하게 계속 흐른다.
// 압축(빨리 넘기기 · 시크)이면 OnSkip이 페이드 없이 같은 의도를 적는다.

public sealed class MiniBgmCommand : CommandBase
{
    private readonly MiniStage _stage;
    private readonly string _key;
    private readonly float _fade;
    private readonly MiniTrace.Entry _trace;

    protected override SkipPolicy SkipPolicy => SkipPolicy.CompleteImmediately;

    public MiniBgmCommand(MiniStage stage, MiniBgmSpec spec, MiniTrace.Entry trace)
    {
        _stage = stage;
        _key = spec.key;
        _fade = spec.fade;
        _trace = trace;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        _trace.Enter(0f);
        _stage.Write(_trace, scope, () => _stage.Bgm.Play(_key, _fade, isSkipping: false));
        _trace.Complete();
        yield break;
    }

    // 압축 진입은 Execute 안에서 취소 검사 직후 동기로 불린다 — 지금 활성 세션이 곧 자기 세션이다.
    protected override void OnSkip()
    {
        _stage.Write(_trace, _stage.ActiveScope, () => _stage.Bgm.Play(_key, _fade, isSkipping: true));
        _trace.Skip();
    }
}

public sealed class MiniStopBgmCommand : CommandBase
{
    private readonly MiniStage _stage;
    private readonly float _fade;
    private readonly MiniTrace.Entry _trace;

    protected override SkipPolicy SkipPolicy => SkipPolicy.CompleteImmediately;

    public MiniStopBgmCommand(MiniStage stage, MiniStopBgmSpec spec, MiniTrace.Entry trace)
    {
        _stage = stage;
        _fade = spec.fade;
        _trace = trace;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        _trace.Enter(0f);
        _stage.Write(_trace, scope, () => _stage.Bgm.Stop(_fade, isSkipping: false));
        _trace.Complete();
        yield break;
    }

    protected override void OnSkip()
    {
        _stage.Write(_trace, _stage.ActiveScope, () => _stage.Bgm.Stop(_fade, isSkipping: true));
        _trace.Skip();
    }
}
