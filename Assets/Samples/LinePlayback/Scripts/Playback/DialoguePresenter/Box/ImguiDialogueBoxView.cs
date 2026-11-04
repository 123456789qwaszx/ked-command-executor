using System.Threading;
using MiniYarn;
using UnityEngine;

// 대사창 뷰 — 상태만 갖고, 그리기는 LinePlaybackDemo.View(IMGUI)가 한다.
// 페이드는 unscaled 시간으로 흐른다. 토큰이 취소되면 그 자리에서 멈추고 최종값을 쓰지 않는다.
public sealed class ImguiDialogueBoxView : IPresentationDialogueBoxView
{
    private readonly DialogueTextView _line = new();

    public float Alpha { get; private set; }
    public string CharacterName { get; private set; }

    public DialogueTextView GetLineText() => _line;

    public void PrimeText(string text, string characterName, bool hasCharacterName)
    {
        _line.SetText(text);
        _line.MaxVisibleCharacters = 0;
        CharacterName = hasCharacterName ? characterName : null;
    }

    public void SetVisibleImmediate(bool visible)
    {
        Alpha = visible ? 1f : 0f;
    }

    public void PrepareHidden()
    {
        Alpha = 0f;
    }

    public YarnTask FadeInAsync(float duration, CancellationToken token) => Fade(1f, duration, token);
    public YarnTask FadeOutAsync(float duration, CancellationToken token) => Fade(0f, duration, token);

    private async YarnTask Fade(float to, float duration, CancellationToken token)
    {
        float from = Alpha;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (token.IsCancellationRequested)
                return;

            Alpha = Mathf.Lerp(from, to, t / duration);
            await YarnTask.Yield();
        }

        if (!token.IsCancellationRequested)
            Alpha = to;
    }
}
