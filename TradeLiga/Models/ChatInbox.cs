namespace TradeLiga.Models;

public enum ConversationKind { Purchase, Sale, Support }

public record ConversationRow(int Id, ConversationKind Kind, string Title, string? Preview, DateTime UpdatedAtUtc, string? PeerName);
public record ChatInbox(IReadOnlyList<ConversationRow> Conversations, int Page, bool HasNext, string? Search, ConversationKind? Kind);
