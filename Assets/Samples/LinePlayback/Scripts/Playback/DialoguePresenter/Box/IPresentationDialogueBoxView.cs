using System.Threading;
using MiniYarn;

// 원본과 같은 계약. 바뀐 곳: TMP_Text → DialogueTextView, 이름표 글자 칸 · 표면 레이아웃 · 표시 위치 되돌리기 없음.
public interface IPresentationDialogueBoxView
{
    DialogueTextView GetLineText();

    void PrimeText(string text, string characterName, bool hasCharacterName);

    void SetVisibleImmediate(bool visible);
    void PrepareHidden();

    // 페이드. 토큰이 취소되면 그 자리에서 멈추고 최종값(보임·숨김)을 쓰지 않는다.
    // 줄 전환이 그 줄의 시각 토큰(LinePresentationRun.VisualToken)을 넘긴다. 줄이 아직 유효한지는 부르는 쪽이 판단한다.
    YarnTask FadeInAsync(float duration, CancellationToken token);
    YarnTask FadeOutAsync(float duration, CancellationToken token);
}
