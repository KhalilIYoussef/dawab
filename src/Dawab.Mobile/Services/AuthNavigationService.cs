namespace Dawab.Mobile.Services;

public interface IAuthNavigationService
{
    event EventHandler? HomeRequested;
    event EventHandler? LoginRequested;
    void RequestHome();
    void RequestLogin();
}

public sealed class AuthNavigationService : IAuthNavigationService
{
    public event EventHandler? HomeRequested;
    public event EventHandler? LoginRequested;

    public void RequestHome() => HomeRequested?.Invoke(this, EventArgs.Empty);
    public void RequestLogin() => LoginRequested?.Invoke(this, EventArgs.Empty);
}
