namespace Company.Shared;

public sealed record Brand(string Name, string Area, string Initial, string Theme,
    string OtherName, string OtherUrl, string ClientId, string CookieName);

public static class DemoUsers
{
    public const string AliceId = "9bf39bcd-d69e-4591-a177-46a0ac8df430";
    public const string BobId = "c2593be8-eb2d-4ab7-85a0-8994258c5d20";
    public const string Password = "Meridian!Demo2026";
}
