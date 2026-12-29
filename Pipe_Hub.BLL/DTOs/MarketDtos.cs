namespace Pipe_Hub.BLL.DTOs;

public sealed record MarketOffer(int Id, int ItemId, int GameId, string Game, string Name,
    string? Description, decimal Price, DateTime CreatedAt, DateTime? ClosedAt, bool Mine,
    bool Sold, bool OwnGame, bool Tradable);

public sealed record MarketSnapshot(decimal Balance, IReadOnlyList<InGameItemDto> Items,
    IReadOnlyList<MarketOffer> Listings);
