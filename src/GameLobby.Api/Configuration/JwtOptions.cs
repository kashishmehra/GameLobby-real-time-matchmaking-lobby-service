namespace GameLobby.Api.Configuration;

public class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "GameLobby";
    public string Audience { get; set; } = "GameLobbyClient";
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 720;
}
