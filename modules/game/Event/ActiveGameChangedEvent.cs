namespace SystemGameManager.Games.Event;

using SystemGameManager.Games.Service;

public sealed record ActiveGameChangedEvent(ActiveGameState? Current, long Revision);
