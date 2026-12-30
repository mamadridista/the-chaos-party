namespace ChaosParty.Domain.Entities;

public class ScoreLedgerEntry
{
    public Guid Id { get; private set; }
    public Guid MatchId { get; private set; }
    public Guid PlayerId { get; private set; }
    public int RoundNumber { get; private set; }
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private ScoreLedgerEntry()
    {
    }

    internal ScoreLedgerEntry(
        Guid matchId,
        Guid playerId,
        int roundNumber,
        decimal amount,
        string reason,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        MatchId = matchId;
        PlayerId = playerId;
        RoundNumber = roundNumber;
        Amount = amount;
        Reason = reason;
        CreatedAt = createdAt;
    }
}