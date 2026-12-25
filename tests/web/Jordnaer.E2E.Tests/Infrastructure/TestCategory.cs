namespace Jordnaer.E2E.Tests.Infrastructure;

public enum TestCategory
{
	UI = 0,
	Authenticated = 1,
	SkipInCi = 2,
	ExternalLogin = 3,

	/// <summary>
	/// Only reads public pages, so it can run against the live site.
	/// </summary>
	Smoke = 4
}