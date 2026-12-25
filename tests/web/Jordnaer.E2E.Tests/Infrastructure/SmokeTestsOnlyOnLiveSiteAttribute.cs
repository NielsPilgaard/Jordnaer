using Jordnaer.E2E.Tests.Infrastructure;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: SmokeTestsOnlyOnLiveSite]

namespace Jordnaer.E2E.Tests.Infrastructure;

/// <summary>
/// Other tests create users, groups and posts, so they must never run against a live site, even if the filter is forgotten.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SmokeTestsOnlyOnLiveSiteAttribute : Attribute, ITestAction
{
	public ActionTargets Targets => ActionTargets.Suite | ActionTargets.Test;

	public void BeforeTest(ITest test)
	{
		if (TestConfiguration.Values.BaseUrl is not null && test.TypeInfo is not null && !IsSmokeTest(test))
		{
			Assert.Ignore("Only smoke tests may run against a live site.");
		}
	}

	public void AfterTest(ITest test) { }

	private static bool IsSmokeTest(ITest? test) =>
		test is not null &&
		(test.Properties["Category"].Contains(nameof(TestCategory.Smoke)) || IsSmokeTest(test.Parent));
}
