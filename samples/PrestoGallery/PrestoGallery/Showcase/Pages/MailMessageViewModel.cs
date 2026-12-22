using CommunityToolkit.Mvvm.ComponentModel;

namespace PrestoGallery.Showcase.Pages;

/// <summary>One message: its text never changes, only the folder it is filed in and how it is picked.</summary>
public sealed partial class MailMessageViewModel(int id, Datasets.Mail mail, DateTime now) : ObservableObject
{
    public Datasets.Mail Mail => mail;

    /// <summary>What marks this message's avatar in the list and in the reader as the same one.</summary>
    public string AvatarKey { get; } = $"avatar-{id}";

    /// <inheritdoc cref="AvatarKey"/>
    public string SubjectKey { get; } = $"subject-{id}";

    public string Initials { get; } = string.Concat(mail.Sender.Split(' ').Select(name => name[0]));

    public string When { get; } = mail.Received.ToString(mail.Received.Date == now.Date ? "HH:mm" : "MMM d");

    [ObservableProperty]
    public partial MailFolder Folder { get; set; }

    [ObservableProperty]
    public partial bool IsPicked { get; set; }

    /// <summary>Whether this is the last message picked, which the picked ones leave outward from.</summary>
    [ObservableProperty]
    public partial bool IsLastPicked { get; set; }
}
