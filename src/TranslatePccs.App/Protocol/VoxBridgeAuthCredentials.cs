namespace TranslatePccs.App.Protocol;

public sealed record VoxBridgeAuthCredentials(string Username, string Password)
{
    public bool HasPassword => !string.IsNullOrWhiteSpace(Password);

    public static VoxBridgeAuthCredentials? CreateOrNull(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        return new VoxBridgeAuthCredentials(
            string.IsNullOrWhiteSpace(username) ? "admin" : username.Trim(),
            password);
    }
}
