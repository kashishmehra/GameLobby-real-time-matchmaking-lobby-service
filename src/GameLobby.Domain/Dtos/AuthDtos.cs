namespace GameLobby.Domain.Dtos;

public record RegisterRequest(string Username, string Email, string Password, string Region = "us-east");

public record LoginRequest(string Username, string Password);

public record AuthResponse(string Token, Guid PlayerId, string Username, int Elo, string Region);
