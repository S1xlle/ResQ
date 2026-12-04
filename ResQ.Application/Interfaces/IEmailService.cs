namespace ResQ.Application.Interfaces;

// Sends emails. A failure is logged and returns false – it never stops the user's action.
public interface IEmailService
{
    Task<bool> SendAsync(string toEmail, string toName, string subject, string htmlBody);
}
