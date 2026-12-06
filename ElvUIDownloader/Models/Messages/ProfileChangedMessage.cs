using CommunityToolkit.Mvvm.Messaging.Messages;

namespace ElvUIDownloader.Models.Messages;

public class ProfileChangedMessage(ProfileModel? value) : ValueChangedMessage<ProfileModel?>(value);