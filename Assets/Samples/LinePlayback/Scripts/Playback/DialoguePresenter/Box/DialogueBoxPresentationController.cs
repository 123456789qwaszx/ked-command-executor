using MiniYarn;

// ked-presentation-runtime의 DialogueBoxPresentationController를 옮긴 것.
// 바뀐 곳: 화자 정책 DB · 표면 레이아웃(surface_layout, .Command.cs) 없음 — 박스 종류와 전환은 줄 태그로만 정한다. 뷰는 하나.
public sealed class DialogueBoxPresentationController
{
    private const DialogueBoxKind DefaultLineBoxKind = DialogueBoxKind.Surface;

    private const float FadeUpDuration = 0.25f;
    private const float FadeDownDuration = 0.1f;

    private readonly IPresentationDialogueBoxView _box;
    private readonly DialogueBoxCurrentState _boxState;

    public DialogueBoxPresentationController(
        DialogueBoxCurrentState dialogueBoxState,
        IPresentationDialogueBoxView box)
    {
        _boxState = dialogueBoxState;
        _box = box;
    }

    // 타이프라이터가 글자를 채워 넣을 대상.
    // ShowLineAsync가 레이아웃을 얹은 뒤에 읽어야 함.
    public DialogueTextView LineTextTarget => _box.GetLineText();

    public async YarnTask ShowLineAsync(
        DialogueBoxPresentationContext ctx)
    {
        DialogueBoxKind nextBoxKind = ResolveNextBoxKind(ctx);
        DialogueBoxTransitionKind transitionKind = ResolveTransitionKind(ctx, _boxState.BoxKind, nextBoxKind);

        await ApplyTransitionAsync(
            transitionKind,
            nextBoxKind,
            ctx.CharacterName,
            ctx);

        // Only the still-valid run is allowed to commit the current box state.
        if (ctx.Run.IsValid)
            _boxState.Commit(nextBoxKind, _box, transitionKind);
    }

    private static DialogueBoxKind ResolveNextBoxKind(DialogueBoxPresentationContext ctx)
    {
        if (DialogueBoxTagResolver.TryResolveBoxKind(
                ctx.Metadata,
                out DialogueBoxKind metadataBoxKind))
            return metadataBoxKind;

        return DefaultLineBoxKind;
    }

    private DialogueBoxTransitionKind ResolveTransitionKind(
        DialogueBoxPresentationContext ctx,
        DialogueBoxKind? currentBoxKind,
        DialogueBoxKind nextBoxKind)
    {
        if (ctx.UseImmediateTransition)
            return DialogueBoxTransitionKind.Cut;

        if (DialogueBoxTagResolver.TryResolveTransitionKind(ctx.Metadata,
                out DialogueBoxTransitionKind metadataTransition))
            return metadataTransition;

        if (!_boxState.IsVisible || currentBoxKind.HasValue == false)
            return DialogueBoxTransitionKind.FadeIn;

        if (currentBoxKind.Value == nextBoxKind)
            return DialogueBoxTransitionKind.Keep;

        return DialogueBoxTransitionKind.FadeOutIn;
    }

    private void ApplyContent(
        string displayCharacterName,
        DialogueBoxPresentationContext ctx)
    {
        _box.PrimeText(
            ctx.Text,
            displayCharacterName,
            ctx.HasCharacterName);
    }

    private async YarnTask ApplyTransitionAsync(
        DialogueBoxTransitionKind transitionKind,
        DialogueBoxKind nextBoxKind,
        string displayCharacterName,
        DialogueBoxPresentationContext ctx)
    {
        bool immediate = ctx.UseImmediateTransition;
        LinePresentationRun run = ctx.Run;

        switch (transitionKind)
        {
            // 같은 종류 - 레이아웃이 그대로라 보이는 채로 교체.
            case DialogueBoxTransitionKind.Keep:
            case DialogueBoxTransitionKind.Cut:
                ApplyContent(displayCharacterName, ctx);
                _box.SetVisibleImmediate(true);

                break;

            // 지금 안 보이는 상태다 - 교체가 화면에 드러나지 않음.
            case DialogueBoxTransitionKind.FadeIn:
                ApplyContent(displayCharacterName, ctx);

                if (immediate)
                    _box.SetVisibleImmediate(true);
                else
                {
                    _box.PrepareHidden();
                    await _box.FadeInAsync(FadeUpDuration, run.VisualToken);
                }

                break;

            // 보이는 중에 종류가 바뀐다 - 교체를 페이드 뒤로 미뤄야 함.
            // 여기서 먼저 교체하면 레이아웃과 화자 이름이 툭 바뀐 뒤에 페이드아웃됨.
            case DialogueBoxTransitionKind.FadeOutIn:
                if (immediate)
                {
                    ApplyContent(displayCharacterName, ctx);
                    _box.SetVisibleImmediate(true);
                    break;
                }

                await _box.FadeOutAsync(FadeDownDuration, run.VisualToken);

                if (!run.IsValid)
                    break;

                _box.SetVisibleImmediate(false);

                ApplyContent(displayCharacterName, ctx);

                _box.PrepareHidden();
                await _box.FadeInAsync(FadeUpDuration, run.VisualToken);

                break;

            // 감추는 것이 목적이지만 내용은 얹는다 —
            // 타이프라이터가 이 박스의 글자 칸에 계속 쓰기 때문이다.
            // 보이는 중이면 FadeOutIn과 같은 까닭으로 사라진 뒤에 얹는다 —
            // 먼저 얹으면 앞 줄 글자가 툭 지워지고 이름표가 바뀐 채 페이드아웃된다.
            // 타이프라이터는 ShowLineAsync가 끝난 뒤에 글자 칸을 받으므로 늦지 않다.
            case DialogueBoxTransitionKind.Hide:
                if (immediate || !_boxState.IsVisible)
                {
                    ApplyContent(displayCharacterName, ctx);
                    _box.SetVisibleImmediate(false);
                    break;
                }

                await _box.FadeOutAsync(FadeDownDuration, run.VisualToken);

                if (!run.IsValid)
                    break;

                _box.SetVisibleImmediate(false);
                ApplyContent(displayCharacterName, ctx);

                break;
        }
    }

    public void CloseAll()
    {
        _box.SetVisibleImmediate(false);
        _boxState.Reset();
    }

    // 뷰가 하나이므로 "중단된 전환이 건드린 박스"와 "현재 박스"가 같은 객체
    public void CleanupStale()
    {
        bool committedVisible = _boxState.IsVisible && _boxState.Box != null;

        _box.SetVisibleImmediate(committedVisible);
    }
}
