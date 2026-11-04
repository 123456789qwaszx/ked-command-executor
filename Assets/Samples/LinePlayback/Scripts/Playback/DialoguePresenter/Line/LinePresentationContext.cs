using MiniYarn;

public enum SeekLineDecision
{
    NotSeeking = 0,
    SkipVisualAndDispatchSeekNext,
    TargetLineReached,
}

// 원본과 같다. 바뀐 곳: TMP_Text → DialogueTextView, Yarn.Markup → MiniYarn.
public sealed class LinePresentationContext
{
    // Input
    public LocalizedLine Line { get; set; }
    public LineCancellationToken Token { get; set; }
    public bool ShouldUseImmediateTransition { get; set; }

    // Seek Kind
    public SeekKind EntrySeekKind { get; set; }

    // Record Decision
    public LineRecordDecision RecordDecision { get; set; }

    // Seek Decision
    public SeekLineDecision SeekDecision { get; set; }

    // Advance Mode
    public LineAdvanceMode AdvanceMode { get; set; }

    // Visual Run
    public LinePresentationRun Run { get; set; }

    // Box Presentation
    public DialogueTextView LineText { get; set; }
    public MarkupParseResult Text { get; set; }

    // Phase Tracking
    public LinePresentationPhase Phase { get; set; } = LinePresentationPhase.None;
}
