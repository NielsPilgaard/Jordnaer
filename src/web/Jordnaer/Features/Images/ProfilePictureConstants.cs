namespace Jordnaer.Features.Images;

public static class ProfilePictureConstants
{
    public const int CroppedImageSize = 200;
    public const int SmallAvatarSize = 40;
    public const int ProfileCardSize = 150;
    public const int FullProfileSize = 250;

    /// <param name="Label"></param>
    /// <param name="Size">How big the picture is on the site.</param>
    /// <param name="DisplaySize">How big the preview is when cropping, so all of them fit side by side on a phone.</param>
    /// <param name="ElementIdSuffix"></param>
    public record PreviewSize(string Label, int Size, int DisplaySize, string ElementIdSuffix)
    {
        public string GetElementId(string componentId) => $"preview-{ElementIdSuffix}-{componentId}";
    }

    public static readonly PreviewSize[] PreviewSizes =
    [
        new PreviewSize("Profilkort", ProfileCardSize, 72, "150"),
        new PreviewSize("Lille avatar", SmallAvatarSize, 40, "40"),
        new PreviewSize("Fuld profil", FullProfileSize, 104, "250")
    ];
}
