using System.Diagnostics.Metrics;
using System.Reflection;

namespace Jordnaer.Features.Metrics;

internal static class JordnaerMetrics
{
	private static readonly AssemblyName AssemblyName = typeof(Program).Assembly.GetName();
	internal static readonly Meter Meter =
		new(name: AssemblyName.Name!,
			version: AssemblyName.Version?.ToString());

	internal static readonly Counter<int> ChatMessagesSentCounter =
		Meter.CreateCounter<int>("jordnaer_chat_messages_sent_total");
	internal static readonly Counter<int> ChatMessagesReceivedCounter =
		Meter.CreateCounter<int>("jordnaer_chat_messages_received_total");
	internal static readonly Counter<int> ChatStartedSentCounter =
		Meter.CreateCounter<int>("jordnaer_chat_chat_started_sent_total");
	internal static readonly Counter<int> ChatStartedReceivedCounter =
		Meter.CreateCounter<int>("jordnaer_chat_chat_started_received_total");

	internal static readonly Counter<int> EmailsSentCounter =
		Meter.CreateCounter<int>("jordnaer_email_emails_sent_total");

	internal static readonly Counter<int> LoginCounter =
		Meter.CreateCounter<int>("jordnaer_auth_login_total");
	internal static readonly Counter<int> ExternalLoginCounter =
		Meter.CreateCounter<int>("jordnaer_auth_external_login_total");
	internal static readonly Counter<int> FirstLoginCounter =
		Meter.CreateCounter<int>("jordnaer_auth_first_login_total");
	internal static readonly Counter<int> LogoutCounter =
		Meter.CreateCounter<int>("jordnaer_auth_logout_total");

	internal static readonly Counter<int> VisitsCounter =
		Meter.CreateCounter<int>("jordnaer_visits_total");
	internal static readonly Counter<int> RegistrationsCounter =
		Meter.CreateCounter<int>("jordnaer_auth_registrations_total");
	internal static readonly Counter<int> ProfilesCompletedCounter =
		Meter.CreateCounter<int>("jordnaer_profile_completed_total");
	internal static readonly Counter<int> GroupMembershipRequestsCounter =
		Meter.CreateCounter<int>("jordnaer_group_membership_requests_total");
	internal static readonly Counter<int> GroupJoinsCounter =
		Meter.CreateCounter<int>("jordnaer_group_joins_total");
	internal static readonly KeyValuePair<string, object?> JoinedWithLink = new("source", "link");

	internal static readonly Counter<int> GroupsCreatedCounter =
		Meter.CreateCounter<int>("jordnaer_groups_created_total");

	internal static readonly Counter<int> GroupSearchesCounter =
		Meter.CreateCounter<int>("jordnaer_group_searches_total");

	internal static readonly Counter<int> UserSearchesCounter =
		Meter.CreateCounter<int>("jordnaer_user_searches_total");

	internal static readonly Counter<int> PostSearchesCounter =
		Meter.CreateCounter<int>("jordnaer_post_searches_total");
	internal static readonly Counter<int> PostsCreatedCounter =
		Meter.CreateCounter<int>("jordnaer_post_created_total");

	/// <summary>
	/// Reports zero for the signup funnel, so Prometheus' increase() also sees the first event after a restart.
	/// </summary>
	internal static void InitializeFunnelCounters()
	{
		Counter<int>[] counters =
		[
			VisitsCounter, RegistrationsCounter, FirstLoginCounter, ProfilesCompletedCounter,
			GroupMembershipRequestsCounter, GroupJoinsCounter, ChatStartedSentCounter, PostsCreatedCounter
		];

		foreach (var counter in counters)
		{
			counter.Add(0);
		}

		GroupJoinsCounter.Add(0, JoinedWithLink);
	}

	internal static readonly Counter<int> AdViewCounter =
		Meter.CreateCounter<int>("jordnaer_ad_views_total");

	internal static readonly Counter<int> GroupPostCreatedConsumerReceivedCounter =
		Meter.CreateCounter<int>("jordnaer_group_post_created_consumer_received_total");
	internal static readonly Counter<int> GroupPostCreatedConsumerSucceededCounter =
		Meter.CreateCounter<int>("jordnaer_group_post_created_consumer_succeeded_total");
	internal static readonly Counter<int> GroupPostCreatedConsumerFailedCounter =
		Meter.CreateCounter<int>("jordnaer_group_post_created_consumer_failed_total");
}