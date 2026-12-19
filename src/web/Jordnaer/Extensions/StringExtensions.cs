using Jordnaer.Features.Profile;
using Microsoft.AspNetCore.Components;

namespace Jordnaer.Extensions;

public static class StringExtensions
{
	public static string Sanitize(this string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return string.Empty;
		}

		var sanitizedValue = MarkdownRenderer.Sanitize(value);
		return sanitizedValue;
	}

	public static MarkupString SanitizeHtml(this string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return MarkdownRenderer.EmptyMarkupString;
		}

		var sanitizedHtml = MarkdownRenderer.Sanitize(value);
		return new MarkupString(sanitizedHtml);
	}
}
