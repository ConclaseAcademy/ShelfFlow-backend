namespace ShelfFlow.API.Services
{
    public interface IEmailService
    {
        Task SendInvitationAsync(
            string recipient,
            string staffName,
            string invitationLink,
            CancellationToken cancellationToken);
    }
}