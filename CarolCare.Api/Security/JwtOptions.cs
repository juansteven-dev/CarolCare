namespace CarolCare.Api.Security;

public sealed class JwtOptions
{
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "CarolCare";
    public string Audience { get; set; } = "CarolCare.Frontend";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
