namespace Jordnaer.Shared;

public static class NotificationSourceType
{
	public const string Chat = "Chat";
	public const string GroupMembership = "GroupMembership";
	public const string GroupInvitation = "GroupInvitation";

	/// <summary>
	/// The source id of notifications with the source type <see cref="GroupMembership"/>.
	/// </summary>
	public static string GroupMembershipId(Guid groupId, string userProfileId) => $"{groupId}:{userProfileId}";
}
