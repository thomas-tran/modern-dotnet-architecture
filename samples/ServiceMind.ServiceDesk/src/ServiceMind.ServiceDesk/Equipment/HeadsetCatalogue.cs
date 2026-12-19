namespace ServiceMind.ServiceDesk.Equipment;

internal static class HeadsetCatalogue
{
    internal const string Item = "headset";
    internal const int Version = 1;
    internal static IReadOnlyList<HeadsetModel> Models { get; } =
        [new("wired-usb", "Wired USB headset"), new("wireless", "Wireless headset")];

    internal static HeadsetModel? Find(string? code) => Models.FirstOrDefault(model => model.Code == code);
}

internal sealed record HeadsetModel(string Code, string Name);
