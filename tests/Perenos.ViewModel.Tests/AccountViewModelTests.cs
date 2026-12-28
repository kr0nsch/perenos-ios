using Perenos.Core;
using Perenos.Core.Ipatool;
using Perenos.Services;
using Perenos.ViewModels;

namespace Perenos.ViewModel.Tests;

public class AccountViewModelTests
{
    [Theory]
    [InlineData("012345", "012345", false)]
    [InlineData(" 012\u00a0345 ", "012345", false)]
    [InlineData("012-345", "012345", false)]
    [InlineData("01234", null, false)]
    [InlineData("0123456", null, true)]
    [InlineData("1a23b4", null, true)]
    [InlineData("０１２３４５", null, true)]
    public async Task CodeSubmissionAcceptsOnlySixAsciiDigits(string input, string? expected, bool error)
    {
        var store = new FakeStore { Account = null };
        var account = new AccountViewModel(store)
        {
            State = AccountState.SignedOut,
            InputEmail = "test@example.com",
            InputPassword = "test",
            IsCodeRequired = true,
            InputCode = input,
        };
        Assert.Equal(error, account.HasCodeFormatError);
        Assert.Equal(expected is not null, account.SignInCommand.CanExecute(null));
        await account.SignInCommand.ExecuteAsync(null);
        Assert.Equal(expected is null ? 0 : 1, store.LoginCalls);
        Assert.Equal(expected, store.Code);
    }

    [Fact]
    public async Task ClosingTheFormClearsCredentialsAndIgnoresALateCodeChallenge()
    {
        var response = new TaskCompletionSource<LoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var account = new AccountViewModel(new FakeStore { Account = null, LoginBehavior = () => response.Task });
        await account.RefreshAsync();
        account.InputEmail = "owner@example.com";
        account.InputPassword = "private";
        account.InputCode = "123456";
        var request = account.SignInCommand.ExecuteAsync(null);

        account.DismissSignIn();
        Assert.Empty(account.InputPassword);
        Assert.Empty(account.InputCode);
        response.SetResult(new LoginResult(LoginStatus.CodeRequired));
        await request;
        Assert.False(account.IsCodeRequired);
        Assert.False(account.IsBusy);
        Assert.True(account.IsSignedOut);
        Assert.Null(account.Error);
    }

    [Fact]
    public async Task BothLoginRequestsUseTheSameAccountBeforeSwitchingTheVisibleState()
    {
        var attempts = 0;
        var store = new FakeStore
        {
            Account = null,
            LoginBehavior = () => Task.FromResult(++attempts == 1
                ? new LoginResult(LoginStatus.CodeRequired)
                : new LoginResult(LoginStatus.SignedIn, new IpatoolAccount("owner@example.com", "Owner"))),
        };
        var services = new AppServices(Path.GetTempPath(), null!);
        var account = new AccountViewModel(store, services);
        await account.RefreshAsync();
        account.InputEmail = " Owner@example.com ";
        account.InputPassword = "password";
        string? activeWhenSignedIn = null;
        account.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AccountViewModel.IsSignedIn) && account.IsSignedIn)
                activeWhenSignedIn = services.Settings.Current.ActiveAccount;
        };

        await account.SignInCommand.ExecuteAsync(null);
        Assert.True(account.IsCodeRequired);
        account.InputCode = "123456";
        await account.SignInCommand.ExecuteAsync(null);

        Assert.Equal(["Owner@example.com", "Owner@example.com"], services.LoginAccounts);
        Assert.Equal("owner@example.com", activeWhenSignedIn);
        Assert.True(account.IsSignedIn);
    }

    [Fact]
    public async Task FailedSignOutKeepsTheAccountSignedInAndShowsAnActionableError()
    {
        var store = new FakeStore
        {
            SignOutBehavior = () => Task.FromException(new IpatoolException(IpatoolErrorKind.Network, "Network unavailable")),
        };
        var account = await SignedInAsync(store);
        var changes = new List<string?>();
        account.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        await account.SignOutCommand.ExecuteAsync(null);

        Assert.True(account.IsSignedIn);
        Assert.Equal("owner@example.com", account.Email);
        Assert.Equal("Owner", account.Name);
        Assert.NotNull(store.Account);
        Assert.Equal(Loc.Get("Account_Error_SignOut"), account.Error);
        Assert.True(account.HasSignOutError);
        Assert.Contains(nameof(AccountViewModel.HasSignOutError), changes);
        Assert.False(account.IsBusy);
        Assert.True(account.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task SuccessfulSignOutClearsTheAccountAndSensitiveForm()
    {
        var store = new FakeStore();
        var account = await SignedInAsync(store);
        account.InputEmail = "stale@example.com";
        account.InputPassword = "old password";
        account.InputCode = "123456";
        account.IsCodeRequired = true;
        account.Error = "Previous error";

        await account.SignOutCommand.ExecuteAsync(null);

        Assert.True(account.IsSignedOut);
        Assert.Null(store.Account);
        Assert.Empty(account.Email);
        Assert.Empty(account.Name);
        Assert.Empty(account.InputEmail);
        Assert.Empty(account.InputPassword);
        Assert.Empty(account.InputCode);
        Assert.False(account.IsCodeRequired);
        Assert.Null(account.Error);
        Assert.False(account.HasSignOutError);
        Assert.False(account.IsBusy);
        Assert.False(account.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task FailedSignOutCanBeRetriedSuccessfully()
    {
        var attempts = 0;
        var store = new FakeStore
        {
            SignOutBehavior = () => ++attempts == 1
                ? Task.FromException(new IOException("First attempt failed"))
                : Task.CompletedTask,
        };
        var account = await SignedInAsync(store);

        await account.SignOutCommand.ExecuteAsync(null);
        Assert.True(account.HasSignOutError);
        Assert.True(account.SignOutCommand.CanExecute(null));

        await account.SignOutCommand.ExecuteAsync(null);

        Assert.Equal(2, store.SignOutCalls);
        Assert.True(account.IsSignedOut);
        Assert.Null(store.Account);
        Assert.Null(account.Error);
        Assert.False(account.HasSignOutError);
    }

    [Fact]
    public async Task SigningOutPreventsAnotherSignOutOrSignInUntilTheRequestCompletes()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new FakeStore { SignOutBehavior = () => completion.Task };
        var account = await SignedInAsync(store);
        account.InputEmail = "another@example.com";
        account.InputPassword = "another password";
        var signOutChanges = 0;
        account.SignOutCommand.CanExecuteChanged += (_, _) => signOutChanges++;

        var signOut = account.SignOutCommand.ExecuteAsync(null);
        try
        {
            Assert.True(account.IsBusy);
            Assert.True(account.IsSignedIn);
            Assert.False(account.SignOutCommand.CanExecute(null));
            Assert.False(account.SignInCommand.CanExecute(null));
            Assert.True(signOutChanges > 0);

            // ExecuteAsync can be called directly even when CanExecute is false.
            await account.SignOutCommand.ExecuteAsync(null);
            await account.SignInCommand.ExecuteAsync(null);

            Assert.Equal(1, store.SignOutCalls);
            Assert.Equal(0, store.LoginCalls);
            Assert.Equal("owner@example.com", account.Email);
        }
        finally
        {
            completion.TrySetResult();
            await signOut;
        }

        Assert.True(account.IsSignedOut);
        Assert.False(account.IsBusy);
    }

    [Fact]
    public async Task SigningInPreventsSignOutUntilSignInCompletes()
    {
        var completion = new TaskCompletionSource<LoginResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new FakeStore { Account = null, LoginBehavior = () => completion.Task };
        var account = new AccountViewModel(store);
        await account.RefreshAsync();
        account.InputEmail = "owner@example.com";
        account.InputPassword = "password";
        Assert.True(account.SignInCommand.CanExecute(null));

        var signIn = account.SignInCommand.ExecuteAsync(null);
        try
        {
            Assert.True(account.IsBusy);
            Assert.False(account.SignOutCommand.CanExecute(null));
            await account.SignOutCommand.ExecuteAsync(null);
            Assert.Equal(0, store.SignOutCalls);
        }
        finally
        {
            completion.TrySetResult(new LoginResult(LoginStatus.SignedIn, new IpatoolAccount("owner@example.com", "Owner")));
            await signIn;
        }

        Assert.True(account.IsSignedIn);
        Assert.Equal("owner@example.com", account.Email);
        Assert.False(account.IsBusy);
        Assert.True(account.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task SignedOutAccountCannotStartARevokeRequest()
    {
        var store = new FakeStore { Account = null };
        var account = new AccountViewModel(store);
        await account.RefreshAsync();

        Assert.False(account.SignOutCommand.CanExecute(null));
        await account.SignOutCommand.ExecuteAsync(null);

        Assert.Equal(0, store.SignOutCalls);
        Assert.True(account.IsSignedOut);
        Assert.Null(account.Error);
    }

    [Fact]
    public async Task UnexpectedSignInErrorShowsGenericMessageAndAllowsASuccessfulRetry()
    {
        var attempts = 0;
        var store = new FakeStore
        {
            Account = null,
            LoginBehavior = () => ++attempts == 1
                ? Task.FromException<LoginResult>(new IOException("temporary disk failure"))
                : Task.FromResult(new LoginResult(LoginStatus.SignedIn, new IpatoolAccount("owner@example.com", "Owner"))),
        };
        var account = new AccountViewModel(store);
        await account.RefreshAsync();
        account.InputEmail = "owner@example.com";
        account.InputPassword = "password";

        await account.SignInCommand.ExecuteAsync(null);

        Assert.True(account.IsSignedOut);
        Assert.Equal(Loc.Get("Account_Error_Generic"), account.Error);
        Assert.DoesNotContain("temporary disk failure", account.Error);
        Assert.False(account.IsBusy);
        Assert.True(account.SignInCommand.CanExecute(null));

        await account.SignInCommand.ExecuteAsync(null);

        Assert.Equal(2, store.LoginCalls);
        Assert.True(account.IsSignedIn);
        Assert.Equal("owner@example.com", account.Email);
        Assert.Null(account.Error);
        Assert.False(account.IsBusy);
    }

    private static async Task<AccountViewModel> SignedInAsync(FakeStore store)
    {
        var account = new AccountViewModel(store);
        await account.RefreshAsync();
        Assert.True(account.IsSignedIn);
        return account;
    }

    private sealed class FakeStore : IAppStoreClient
    {
        public bool IsAvailable => true;

        public IpatoolAccount? Account { get; set; } = new("owner@example.com", "Owner");

        public Func<Task>? SignOutBehavior { get; init; }

        public Func<Task<LoginResult>>? LoginBehavior { get; init; }

        public int SignOutCalls { get; private set; }

        public int LoginCalls { get; private set; }

        public string? Code { get; private set; }

        public Task<IpatoolAccount?> GetAccountAsync(CancellationToken cancellationToken = default) => Task.FromResult(Account);

        public Task<IReadOnlyList<OwnedApp>> GetOwnedAppsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public async Task<LoginResult> LoginAsync(string email, string password, string? authCode, CancellationToken cancellationToken = default)
        {
            LoginCalls++;
            Code = authCode;
            var result = LoginBehavior is null
                ? new LoginResult(LoginStatus.SignedIn, new IpatoolAccount(email, "Owner"))
                : await LoginBehavior();
            if (result.Status == LoginStatus.SignedIn)
                Account = result.Account;
            return result;
        }

        public async Task SignOutAsync(CancellationToken cancellationToken = default)
        {
            SignOutCalls++;
            if (SignOutBehavior is not null)
                await SignOutBehavior();
            Account = null;
        }

        public Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
