namespace Framework.Social;

public readonly record struct DiscordPresence(
    string? Details,
    string? State,
    string? LargeImageKey,
    string? LargeImageText,
    string? SmallImageKey,
    string? SmallImageText,
    long StartTimestamp,
    int PartySize,
    int PartyMax)
{
    public bool IsEmpty =>
        string.IsNullOrEmpty(Details) &&
        string.IsNullOrEmpty(State) &&
        string.IsNullOrEmpty(LargeImageKey) &&
        string.IsNullOrEmpty(SmallImageKey);
}
