namespace GameLobby.Domain.Enums;

public enum LobbyStatus
{
    Forming = 0,
    Ready = 1,
    InGame = 2,
    Completed = 3,
    Cancelled = 4
}

public enum SessionStatus
{
    Created = 0,
    InProgress = 1,
    Completed = 2,
    Abandoned = 3
}
