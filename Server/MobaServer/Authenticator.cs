public interface IAuthenticator
{
    bool TryAuthenticate(string username, string password);
}

/// <summary>
/// Development placeholder: any username with the shared password is accepted.
/// Replace with a real account or platform (Steam, etc.) check before going public.
/// </summary>
public sealed class DevAuthenticator : IAuthenticator
{
    private const string SharedPassword = "dev";

    public bool TryAuthenticate(string username, string password)
    {
        return !string.IsNullOrWhiteSpace(username)
            && username.Length <= 32
            && password == SharedPassword;
    }
}