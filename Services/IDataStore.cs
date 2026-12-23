using DefterMvc.Models;

namespace DefterMvc.Services;

public enum LoginResult { Success, Invalid, LockedOut }

public record EmailConfig(string Host, int Port, string Username, string Password, string FromAddress, string FromName);

public interface IDataStore
{
    List<Post> GetPosts(string? status = null);
    Post? GetPost(string id);
    void AddPost(Post post);
    bool UpdatePost(Post updated);
    bool DeletePost(string id);
    void IncrementViews(string id);
    void MarkNotified(string id);

    List<Subscriber> GetSubscribers(bool confirmedOnly = false);
    Subscriber? FindSubscriber(string email);
    Subscriber? GetSubscriberByToken(string token);
    Subscriber AddSubscriber(string email);
    void ConfirmSubscriber(Subscriber subscriber);
    bool DeleteSubscriber(string id);

    SiteSettings GetSettings();
    void SaveSettings(SiteSettings settings);

    LoginResult ValidateAdmin(string username, string password);
    bool MustChangePassword();
    bool ChangePassword(string currentPassword, string newPassword);
    void ResetAdminPassword(string newPassword);
    string GetPasswordStamp();

    EmailConfig GetEmailConfig();
    void SaveEmailConfig(string host, int port, string username, string? password, string fromAddress, string fromName);
}
