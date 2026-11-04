using MiniYarn;

public readonly struct YarnLineMeta
{
    public readonly string lineId;
    public readonly string charName;
    public readonly string rawText;

    public YarnLineMeta(string lineId, string charName, string rawText)
    {
        this.lineId = lineId;
        this.charName = charName;
        this.rawText = rawText;
    }
}

// 원본과 같다. 바뀐 곳: 보이스 키 없음(백로그에 적지 않는다).
public sealed class YarnLineBoundary
{
    private readonly BacklogRecorder _backlogRecorder;
    private readonly RollbackHistory _rollbackHistory;

    public YarnLineBoundary(
        BacklogRecorder backlogRecorder,
        RollbackHistory rollbackHistory)
    {
        _backlogRecorder = backlogRecorder;
        _rollbackHistory = rollbackHistory;
    }

    public YarnLineMeta BuildLineMeta(LocalizedLine line)
    {
        return new YarnLineMeta(
            line.TextID,
            line.CharacterName,
            line.TextWithoutCharacterName.Text);
    }

    public void CommitLineEntered(YarnLineMeta meta, LineRecordDecision decision)
    {
        if (decision.RecordBacklog)
            _backlogRecorder.Record(meta);

        if (decision.AddRollbackPoint)
            _rollbackHistory.AddRollbackPoint(meta);
    }
}
