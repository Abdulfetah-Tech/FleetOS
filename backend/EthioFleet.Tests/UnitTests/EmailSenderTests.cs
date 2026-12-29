using EthioFleet.Application.Authentication;
using EthioFleet.Infrastructure.Configuration;
using EthioFleet.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EthioFleet.Tests.UnitTests;

public sealed class EmailSenderTests
{
    [Fact]
    public void IsConfiguredRequiresServerSenderAndAuthentication()
    {
        var sender = CreateSender(new SmtpSettings
        {
            Server = "smtp.example.com",
            Port = 587,
            SenderName = "EthioFleet",
            SenderEmail = "noreply@example.com",
            Username = "smtp-user",
            Password = ""
        });

        Assert.False(sender.IsConfigured);
    }

    [Fact]
    public void IsConfiguredAllowsAnonymousSmtp()
    {
        var sender = CreateSender(new SmtpSettings
        {
            Server = "smtp.example.com",
            Port = 25,
            SenderName = "EthioFleet",
            SenderEmail = "noreply@example.com"
        });

        Assert.True(sender.IsConfigured);
    }

    [Fact]
    public async Task SendAsyncRejectsUnconfiguredDeliveryBeforeConnecting()
    {
        var sender = CreateSender(new SmtpSettings());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync(
                new EmailMessage("person@example.com", "Subject", "Body"),
                CancellationToken.None));

        Assert.Equal("SMTP email delivery is not configured.", exception.Message);
    }

    [Fact]
    public async Task SendAsyncRejectsInvalidRecipient()
    {
        var sender = CreateSender(new SmtpSettings
        {
            Server = "smtp.example.com",
            Port = 25,
            SenderName = "EthioFleet",
            SenderEmail = "noreply@example.com"
        });

        await Assert.ThrowsAsync<ArgumentException>(() =>
            sender.SendAsync(
                new EmailMessage("not-an-email", "Subject", "Body"),
                CancellationToken.None));
    }

    private static EmailSender CreateSender(SmtpSettings settings) =>
        new(
            Options.Create(settings),
            NullLogger<EmailSender>.Instance);
}
