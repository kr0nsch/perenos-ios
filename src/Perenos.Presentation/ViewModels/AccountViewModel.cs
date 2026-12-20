using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core;
using Perenos.Core.Ipatool;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum AccountState
{
    Checking,
    SignedOut,
    SignedIn,
    Unavailable,
}

/// <summary>
/// App Store sign-in. The password is handed to ipatool for this one request and then cleared;
/// Perenos never writes it anywhere.
/// </summary>
public sealed partial class AccountViewModel(IAppStoreClient ipatool, AppServices? services = null) : ObservableObject
{
    /// <summary>Apple Accounts signed in on this copy, for quick switching.</summary>
    public System.Collections.ObjectModel.ObservableCollection<string> KnownAccounts { get; } = [];

    public bool HasKnownAccounts => KnownAccounts.Count > 0;

    private void RefreshKnown()
    {
        KnownAccounts.Clear();
        if (services is not null)
            foreach (var account in services.Settings.Current.KnownAccounts)
                KnownAccounts.Add(account);
        OnPropertyChanged(nameof(HasKnownAccounts));
    }

    [RelayCommand]
    private async Task SwitchAccountAsync(string email)
    {
        if (services is null || IsBusy || IsChecking || string.IsNullOrWhiteSpace(email))
            return;
        DismissSignIn();
        IsBusy = true;
        try
        {
            services.SwitchAccount(email);
            await RefreshAsync();
            RefreshKnown();
        }
        finally
        {
            IsBusy = false;
        }
    }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSignedIn), nameof(IsSignedOut), nameof(IsChecking), nameof(TitleBarText), nameof(IsUnavailable), nameof(HasSignOutError))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand), nameof(SignOutCommand))]
    public partial AccountState State { get; set; } = AccountState.Checking;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleBarText), nameof(SignedInText))]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SignedInText))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string InputEmail { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string InputPassword { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string InputCode { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SignInButtonText))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial bool IsCodeRequired { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand), nameof(SignOutCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasSignOutError))]
    public partial string? Error { get; set; }

    public bool IsSignedIn => State == AccountState.SignedIn;

    public bool IsSignedOut => State == AccountState.SignedOut;

    public bool IsChecking => State == AccountState.Checking;

    public bool IsUnavailable => State == AccountState.Unavailable;

    public bool IsIdle => !IsBusy;

    public bool HasError => !string.IsNullOrEmpty(Error);

    public bool HasSignOutError => IsSignedIn && HasError;

    public string TitleBarText => State == AccountState.SignedIn ? Email : Loc.Get("Account_SignIn");

    public string SignedInText => string.IsNullOrWhiteSpace(Name) ? Email : $"{Name}  ·  {Email}";

    public string SignInButtonText => IsCodeRequired ? Loc.Get("Account_Verify") : Loc.Get("Account_SignIn");

    partial void OnInputEmailChanged(string oldValue, string newValue)
    {
        if (IsCodeRequired && !oldValue.Trim().Equals(newValue.Trim(), StringComparison.OrdinalIgnoreCase))
            CancelCode();
    }

    public async Task RefreshAsync()
    {
        RefreshKnown();
        if (!ipatool.IsAvailable)
        {
            State = AccountState.Unavailable;
            return;
        }

        State = AccountState.Checking;
        try
        {
            var account = services is null ? await ipatool.GetAccountAsync() : await services.GetAccountAsync();
            if (account is null)
            {
                Email = "";
                Name = "";
                State = AccountState.SignedOut;
                return;
            }

            Email = account.Email;
            Name = account.Name;
            State = AccountState.SignedIn;
            RefreshKnown();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Could not read the App Store account.", ex);
            State = AccountState.SignedOut;
        }
    }

    private bool CanSignIn() =>
        IsSignedOut && !IsBusy && InputEmail.Trim().Length > 0 && InputPassword.Length > 0 && (!IsCodeRequired || InputCode.Trim().Length >= 6);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private async Task SignInAsync(CancellationToken cancellationToken)
    {
        if (!CanSignIn())
            return;

        IsBusy = true;
        Error = null;
        try
        {
            var email = InputEmail.Trim();
            services?.PrepareAccountSignIn(email);
            var result = await ipatool.LoginAsync(email, InputPassword, IsCodeRequired ? InputCode : null, cancellationToken);
            if (cancellationToken.IsCancellationRequested && result.Status != LoginStatus.SignedIn)
                return;
            switch (result.Status)
            {
                case LoginStatus.SignedIn:
                    Email = result.Account?.Email is { Length: > 0 } signedInEmail ? signedInEmail : email;
                    Name = result.Account?.Name ?? "";
                    services?.RememberAccount(Email);
                    State = AccountState.SignedIn;
                    RefreshKnown();
                    ResetForm();
                    break;
                case LoginStatus.CodeRequired when IsCodeRequired:
                    Error = Loc.Get("Account_Error_Code");
                    InputCode = "";
                    break;
                case LoginStatus.CodeRequired:
                    IsCodeRequired = true;
                    break;
                default:
                    Error = FriendlyError(result.Error);
                    break;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The user closed the form or left the sign-in step.
        }
        catch (IpatoolException ex)
        {
            Error = ex.Kind switch
            {
                IpatoolErrorKind.Network => Loc.Get("Account_Error_Network"),
                IpatoolErrorKind.KeychainAccess => Loc.Get("Account_Error_Keychain"),
                _ => FriendlyError(ex.Message),
            };
        }
        catch (Exception ex)
        {
            AppLog.Warn("Sign-in failed unexpectedly.", ex);
            Error = Loc.Get("Account_Error_Generic");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Apple rejected the saved session; ask for the password again (email prefilled).</summary>
    public void MarkSessionExpired()
    {
        if (State != AccountState.SignedIn)
            return;
        InputEmail = Email;
        Error = Loc.Get("Account_Error_Expired");
        State = AccountState.SignedOut;
    }

    private bool CanSignOut() => IsSignedIn && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanSignOut))]
    private async Task SignOutAsync()
    {
        if (!CanSignOut())
            return;

        IsBusy = true;
        Error = null;
        try
        {
            await ipatool.SignOutAsync();
            Email = "";
            Name = "";
            InputEmail = "";
            ResetForm();
            State = AccountState.SignedOut;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Sign-out failed.", ex);
            Error = Loc.Get("Account_Error_SignOut");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelCode()
    {
        IsCodeRequired = false;
        InputCode = "";
        Error = null;
    }

    public void RefreshLocalization() => OnPropertyChanged((string?)null);

    public void DismissSignIn()
    {
        if (SignInCommand.IsRunning && !IsSignedIn)
            SignInCommand.Cancel();
        ResetForm();
    }

    private void ResetForm()
    {
        InputPassword = "";
        InputCode = "";
        IsCodeRequired = false;
        Error = null;
    }

    private static string FriendlyError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return Loc.Get("Account_Error_Generic");
        var lower = error.ToLowerInvariant();
        if (lower.Contains("password") && (lower.Contains("incorrect") || lower.Contains("invalid")))
            return Loc.Get("Account_Error_Password");
        if (lower.Contains("disabled") || lower.Contains("locked"))
            return Loc.Get("Account_Error_Disabled");
        return Loc.Format("Account_Error_Apple", error.TrimEnd('.'));
    }
}
