using QRCoder;

namespace Jordnaer.Features.Membership;

public static class QrCode
{
	/// <summary>
	/// Big enough to print on a poster.
	/// </summary>
	private const int PixelsPerModule = 20;

	public static byte[] ToPng(string text)
	{
		using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.M);
		using var code = new PngByteQRCode(data);

		return code.GetGraphic(PixelsPerModule);
	}
}
