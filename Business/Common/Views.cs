using FindIt.Persistence.Entities;

namespace FindIt.Business.Common
{
    // Public view of an item: public fields only (ADR-005, ASR2). Used for cards and lists.
    public record ItemCard(
        int Id,
        ItemType Type,
        string CategoryName,
        string Description,
        string Location,
        DateTime EventDate,
        ItemStatus Status,
        string? PhotoFileName,
        DateTime CreatedAt);
}
