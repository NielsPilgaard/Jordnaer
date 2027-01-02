using System.Security.Cryptography;
using System.Text;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Chat;
using Jordnaer.Features.Email;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Shared.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OneOf;
using OneOf.Types;

namespace Jordnaer.Features.Membership;

public interface IMembershipService
{
	Task<OneOf<Success, Error<MembershipStatus>, Error<string>>> RequestMembership(
		string groupName,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Takes back the current user's request to join, if the group has not answered it yet.
	/// </summary>
	Task<OneOf<Success, Error<string>>> WithdrawRequestAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> LeaveMembership(
		string groupName,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> InviteUserToGroupAsync(
		Guid groupId,
		string userId,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> InviteByEmailAsync(
		Guid groupId,
		string email,
		CancellationToken cancellationToken = default);

	Task<OneOf<PendingGroupInvite, NotFound, Error<string>>> ValidateInviteTokenAsync(
		string token,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, NotFound, Error<string>>> AcceptPendingInviteAsync(
		string userId,
		string token,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> AcceptGroupInviteAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	Task<OneOf<Success, Error<string>>> DeclineGroupInviteAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	Task<List<GroupInviteDto>> GetPendingInvitesForUserAsync(
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets the group's open invite link. Only for the group's admins.
	/// </summary>
	Task<OneOf<GroupInviteLink, NotFound, Error<string>>> GetInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Creates an invite link, or returns the open one if the group has one. Only for the group's admins.
	/// </summary>
	Task<OneOf<GroupInviteLink, Error<string>>> CreateInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Closes the group's open invite link for good. Only for the group's admins.
	/// </summary>
	Task<OneOf<Success, Error<string>>> RevokeInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets what a visitor sees when they open an invite link. Works for logged-out visitors.
	/// </summary>
	Task<OneOf<GroupInviteLinkDto, NotFound>> OpenInviteLinkAsync(
		string token,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Makes the current user an active member. Returns the status of the link if it can't be used.
	/// </summary>
	Task<OneOf<Success, Error<GroupInviteLinkStatus>, NotFound, Error<string>>> JoinWithInviteLinkAsync(
		string token,
		CancellationToken cancellationToken = default);
}

public class MembershipService(CurrentUser currentUser,
	IDbContextFactory<JordnaerDbContext> contextFactory,
	IEmailService emailService,
	ILogger<MembershipService> logger,
	INotificationService inAppNotificationService,
	INotificationSettingsService notificationSettingsService,
	IOptions<AppOptions> appOptions) : IMembershipService
{
	internal static readonly TimeSpan InviteLinkLifetime = TimeSpan.FromDays(90);

	public async Task<OneOf<Success, Error<MembershipStatus>, Error<string>>> RequestMembership(
		string groupName,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var group = await context.Groups
									 .Where(x => x.Name == groupName)
									 .Include(x => x.Memberships.Where(membership => membership.UserProfileId == currentUser.Id))
									 .FirstOrDefaultAsync(cancellationToken);
			if (group is null)
			{
				return new Error<string>($"Gruppen {groupName} kunne ikke findes.");
			}

			var existingMembership = group.Memberships.FirstOrDefault(x => x.UserProfileId == currentUser.Id);
			if (existingMembership is not null)
			{
				// Allow re-application if user has left or been rejected
				if (existingMembership.MembershipStatus is MembershipStatus.Left or MembershipStatus.Rejected)
				{
					existingMembership.MembershipStatus = MembershipStatus.PendingApprovalFromGroup;
					// Former admins keep their levels when they leave, but an approval only makes ordinary members
					existingMembership.PermissionLevel = PermissionLevel.Write;
					existingMembership.OwnershipLevel = OwnershipLevel.Member;
					existingMembership.LastUpdatedUtc = DateTime.UtcNow;
					existingMembership.UserInitiatedMembership = true;
					await context.SaveChangesAsync(cancellationToken);
					JordnaerMetrics.GroupMembershipRequestsCounter.Add(1);

					// Send in-app notifications to group admins (includes email if enabled in preferences)
					await NotifyAdminsOfMembershipRequestAsync(context, group, cancellationToken);

					return new Success();
				}

				return new Error<MembershipStatus>(existingMembership.MembershipStatus);
			}

			context.GroupMemberships.Add(new GroupMembership
			{
				GroupId = group.Id,
				UserProfileId = currentUser.Id!,
				MembershipStatus = MembershipStatus.PendingApprovalFromGroup,
				PermissionLevel = PermissionLevel.Write,
				UserInitiatedMembership = true,
				CreatedUtc = DateTime.UtcNow,
				LastUpdatedUtc = DateTime.UtcNow,
				OwnershipLevel = OwnershipLevel.Member
			});

			await context.SaveChangesAsync(cancellationToken);
			JordnaerMetrics.GroupMembershipRequestsCounter.Add(1);

			// Send in-app notifications to group admins (includes email if enabled in preferences)
			await NotifyAdminsOfMembershipRequestAsync(context, group, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> WithdrawRequestAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		if (currentUser.Id is null)
		{
			return new Error<string>("Du skal være logget ind for at fortryde en anmodning.");
		}

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var withdrawnRequests = await context.GroupMemberships
				.Where(x => x.GroupId == groupId &&
							x.UserProfileId == currentUser.Id &&
							x.MembershipStatus == MembershipStatus.PendingApprovalFromGroup)
				.ExecuteUpdateAsync(x => x
					.SetProperty(y => y.MembershipStatus, MembershipStatus.Left)
					.SetProperty(y => y.LastUpdatedUtc, DateTime.UtcNow), cancellationToken);

			if (withdrawnRequests == 0)
			{
				return new Error<string>("Anmodningen kan ikke fortrydes, for den venter ikke længere på svar.");
			}

			await inAppNotificationService.DeleteSourceForAllAsync(
				NotificationType.GroupMembershipRequest,
				NotificationSourceType.GroupMembership,
				NotificationSourceType.GroupMembershipId(groupId, currentUser.Id),
				cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> LeaveMembership(
		string groupName,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var membership = await context.GroupMemberships
				.Include(x => x.Group)
				.FirstOrDefaultAsync(x => x.Group.Name == groupName && x.UserProfileId == currentUser.Id, cancellationToken);

			if (membership is null)
			{
				return new Error<string>("Du er ikke medlem af denne gruppe.");
			}

			if (membership.MembershipStatus != MembershipStatus.Active)
			{
				return new Error<string>("Du kan kun forlade grupper, hvor du er et aktivt medlem.");
			}

			if (membership.OwnershipLevel == OwnershipLevel.Owner)
			{
				return new Error<string>("Ejeren kan ikke forlade gruppen. Overdrag først ejerskabet til et andet medlem.");
			}

			// Soft delete: change status to Left instead of removing the record
			membership.MembershipStatus = MembershipStatus.Left;
			membership.LastUpdatedUtc = DateTime.UtcNow;

			await using var transaction = await context.LockGroupChatsAsync(membership.GroupId, cancellationToken);
			var deletedNotificationIds = await context.UpdateGroupChatsAsync(membership, cancellationToken);
			await context.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);

			await inAppNotificationService.AnnounceDeletedAsync(membership.UserProfileId, deletedNotificationIds, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> InviteUserToGroupAsync(
		Guid groupId,
		string userId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			// Prevent self-invitation
			if (userId == currentUser.Id)
			{
				return new Error<string>("Du kan ikke invitere dig selv til en gruppe.");
			}

			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			// Check if current user is admin or owner of the group
			var currentUserCanInvite = await IsCurrentUserGroupAdminAsync(context, groupId, cancellationToken);

			if (!currentUserCanInvite)
			{
				return new Error<string>("Du har ikke tilladelse til at invitere medlemmer til denne gruppe.");
			}

			// Get group first
			var group = await context.Groups.FindAsync([groupId], cancellationToken);
			if (group is null)
			{
				return new Error<string>("Gruppen kunne ikke findes.");
			}

			// Check if user already has a membership (active, pending, etc.)
			var existingMembership = await context.GroupMemberships
				.FirstOrDefaultAsync(x => x.GroupId == groupId && x.UserProfileId == userId, cancellationToken);

			if (existingMembership is not null)
			{
				// Allow re-invitation if user has left or been rejected
				if (existingMembership.MembershipStatus is MembershipStatus.Left or MembershipStatus.Rejected)
				{
					existingMembership.MembershipStatus = MembershipStatus.PendingApprovalFromUser;
					existingMembership.RejectedByGroup = false;
					existingMembership.LastUpdatedUtc = DateTime.UtcNow;
					existingMembership.UserInitiatedMembership = false;
					await context.SaveChangesAsync(cancellationToken);

					// Send in-app notification to the invited user (includes email if enabled in preferences)
					await SendGroupInviteNotificationAsync(group, userId, cancellationToken);

					return new Success();
				}

				return new Error<string>("Brugeren er allerede medlem af gruppen eller har en aktiv anmodning.");
			}

			// Create new membership with PendingApprovalFromUser status
			context.GroupMemberships.Add(new GroupMembership
			{
				GroupId = groupId,
				UserProfileId = userId,
				MembershipStatus = MembershipStatus.PendingApprovalFromUser,
				PermissionLevel = PermissionLevel.Write,
				UserInitiatedMembership = false,
				CreatedUtc = DateTime.UtcNow,
				LastUpdatedUtc = DateTime.UtcNow,
				OwnershipLevel = OwnershipLevel.Member
			});

			await context.SaveChangesAsync(cancellationToken);

			// Send in-app notification to the invited user (includes email if enabled in preferences)
			await SendGroupInviteNotificationAsync(group, userId, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> AcceptGroupInviteAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var membership = await context.GroupMemberships
				.FirstOrDefaultAsync(x => x.GroupId == groupId &&
										  x.UserProfileId == currentUser.Id &&
										  x.MembershipStatus == MembershipStatus.PendingApprovalFromUser,
					cancellationToken);

			if (membership is null)
			{
				return new Error<string>("Invitationen kunne ikke findes.");
			}

			membership.MembershipStatus = MembershipStatus.Active;
			// Former admins keep their levels when they leave, but an invitation only makes ordinary members
			membership.PermissionLevel = PermissionLevel.Write;
			membership.OwnershipLevel = OwnershipLevel.Member;
			membership.LastUpdatedUtc = DateTime.UtcNow;

			await context.SaveChangesAsync(cancellationToken);
			JordnaerMetrics.GroupJoinsCounter.Add(1);

			await ClearInvitationNotificationAsync(groupId, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> DeclineGroupInviteAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var membership = await context.GroupMemberships
				.FirstOrDefaultAsync(x => x.GroupId == groupId &&
										  x.UserProfileId == currentUser.Id &&
										  x.MembershipStatus == MembershipStatus.PendingApprovalFromUser,
					cancellationToken);

			if (membership is null)
			{
				return new Error<string>("Invitationen kunne ikke findes.");
			}

			// Remove the membership record when declined
			context.GroupMemberships.Remove(membership);
			await context.SaveChangesAsync(cancellationToken);

			await ClearInvitationNotificationAsync(groupId, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<List<GroupInviteDto>> GetPendingInvitesForUserAsync(
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var invites = await context.GroupMemberships
				.AsNoTracking()
				.Where(x => x.UserProfileId == currentUser.Id &&
							x.MembershipStatus == MembershipStatus.PendingApprovalFromUser)
				.Select(x => new GroupInviteDto
				{
					GroupId = x.GroupId,
					GroupName = x.Group.Name,
					GroupDescription = x.Group.Description,
					GroupProfilePictureUrl = x.Group.ProfilePictureUrl,
					InvitedByUserName = "Gruppe administrator", // We don't track who sent the invite currently
					InvitedAtUtc = x.CreatedUtc
				})
				.ToListAsync(cancellationToken);

			return invites;
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return [];
		}
	}

	public async Task<OneOf<Success, Error<string>>> InviteByEmailAsync(
		Guid groupId,
		string email,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			// Check if current user is admin or owner of the group
			var currentUserCanInvite = await IsCurrentUserGroupAdminAsync(context, groupId, cancellationToken);

			if (!currentUserCanInvite)
			{
				return new Error<string>("Du har ikke tilladelse til at invitere medlemmer til denne gruppe.");
			}

			// Get group
			var group = await context.Groups.FindAsync([groupId], cancellationToken);
			if (group is null)
			{
				return new Error<string>("Gruppen kunne ikke findes.");
			}

			// Check if email is already registered
			var existingUser = await context.Users
				.AsNoTracking()
				.FirstOrDefaultAsync(x => x.Email == email, cancellationToken);

			if (existingUser is not null)
			{
				// User exists - use existing invite flow
				return await InviteUserToGroupAsync(groupId, existingUser.Id, cancellationToken);
			}

			// Check if there's already a pending invite for this email/group
			var existingInvite = await context.PendingGroupInvites
				.FirstOrDefaultAsync(x => x.Email == email &&
										  x.GroupId == groupId &&
										  x.Status == PendingInviteStatus.Pending,
					cancellationToken);

			if (existingInvite is not null)
			{
				// Check if it's expired
				if (existingInvite.ExpiresAtUtc < DateTime.UtcNow)
				{
					// Expire the old invite and create a new one
					existingInvite.Status = PendingInviteStatus.Expired;
				}
				else
				{
					return new Error<string>("Der er allerede sendt en invitation til denne email-adresse.");
				}
			}

			// Generate secure token
			var token = GenerateSecureToken();
			var tokenHash = HashToken(token);

			// Create pending invite
			var pendingInvite = new PendingGroupInvite
			{
				Id = Guid.NewGuid(),
				GroupId = groupId,
				Email = email,
				TokenHash = tokenHash,
				Status = PendingInviteStatus.Pending,
				CreatedUtc = DateTime.UtcNow,
				ExpiresAtUtc = DateTime.UtcNow.AddDays(7),
				InvitedByUserId = currentUser.Id
			};

			context.PendingGroupInvites.Add(pendingInvite);
			await context.SaveChangesAsync(cancellationToken);

			// Send email with invite link
			try
			{
				await emailService.SendGroupInviteEmailToNewUserAsync(email, group.Name, token, cancellationToken);
			}
			catch (Exception notificationException)
			{
				logger.LogError(notificationException, "Failed to send invite email to {Email} for group {GroupName}", MaskedEmail.Mask(email), group.Name);
			}

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<PendingGroupInvite, NotFound, Error<string>>> ValidateInviteTokenAsync(
		string token,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var tokenHash = HashToken(token);

			var invite = await context.PendingGroupInvites
				.Include(x => x.Group)
				.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

			if (invite is null)
			{
				return new NotFound();
			}

			if (invite.Status == PendingInviteStatus.Accepted)
			{
				return new Error<string>("Denne invitation er allerede blevet brugt.");
			}

			if (invite.Status == PendingInviteStatus.Expired || invite.ExpiresAtUtc < DateTime.UtcNow)
			{
				// Mark as expired if not already
				if (invite.Status != PendingInviteStatus.Expired)
				{
					invite.Status = PendingInviteStatus.Expired;
					await context.SaveChangesAsync(cancellationToken);
				}

				return new Error<string>("Denne invitation er udløbet. Bed om en ny invitation.");
			}

			return invite;
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, NotFound, Error<string>>> AcceptPendingInviteAsync(
		string userId,
		string token,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var tokenHash = HashToken(token);

			var invite = await context.PendingGroupInvites
				.Include(x => x.Group)
				.FirstOrDefaultAsync(x => x.TokenHash == tokenHash &&
										  x.Status == PendingInviteStatus.Pending,
					cancellationToken);

			if (invite is null)
			{
				return new NotFound();
			}

			if (invite.ExpiresAtUtc < DateTime.UtcNow)
			{
				invite.Status = PendingInviteStatus.Expired;
				await context.SaveChangesAsync(cancellationToken);
				return new Error<string>("Denne invitation er udløbet.");
			}

			// Check if user already has a membership
			var existingMembership = await context.GroupMemberships
				.FirstOrDefaultAsync(x => x.GroupId == invite.GroupId && x.UserProfileId == userId, cancellationToken);

			if (existingMembership is not null)
			{
				if (existingMembership.MembershipStatus == MembershipStatus.Active)
				{
					// Already a member - just mark invite as accepted
					invite.Status = PendingInviteStatus.Accepted;
					invite.AcceptedAtUtc = DateTime.UtcNow;
					await context.SaveChangesAsync(cancellationToken);
					return new Success();
				}

				// Update existing membership to active
				existingMembership.MembershipStatus = MembershipStatus.Active;
				// Former admins keep their levels when they leave, but an invitation only makes ordinary members
				existingMembership.PermissionLevel = PermissionLevel.Write;
				existingMembership.OwnershipLevel = OwnershipLevel.Member;
				existingMembership.RejectedByGroup = false;
				existingMembership.LastUpdatedUtc = DateTime.UtcNow;
				existingMembership.UserInitiatedMembership = false;
			}
			else
			{
				// Create new membership
				context.GroupMemberships.Add(new GroupMembership
				{
					GroupId = invite.GroupId,
					UserProfileId = userId,
					MembershipStatus = MembershipStatus.Active,
					PermissionLevel = PermissionLevel.Write,
					UserInitiatedMembership = false,
					CreatedUtc = DateTime.UtcNow,
					LastUpdatedUtc = DateTime.UtcNow,
					OwnershipLevel = OwnershipLevel.Member
				});
			}

			// Mark invite as accepted
			invite.Status = PendingInviteStatus.Accepted;
			invite.AcceptedAtUtc = DateTime.UtcNow;

			await context.SaveChangesAsync(cancellationToken);
			JordnaerMetrics.GroupJoinsCounter.Add(1);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<GroupInviteLink, NotFound, Error<string>>> GetInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
			if (!await IsCurrentUserGroupAdminAsync(context, groupId, cancellationToken))
			{
				return new Error<string>("Du har ikke tilladelse til at invitere medlemmer til denne gruppe.");
			}

			var link = await FindOpenInviteLinkAsync(context, groupId, cancellationToken);

			return link is null ? new NotFound() : link;
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<GroupInviteLink, Error<string>>> CreateInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
			if (!await IsCurrentUserGroupAdminAsync(context, groupId, cancellationToken))
			{
				return new Error<string>("Du har ikke tilladelse til at invitere medlemmer til denne gruppe.");
			}

			var existingLink = await FindOpenInviteLinkAsync(context, groupId, cancellationToken);
			if (existingLink is not null)
			{
				return existingLink;
			}

			var utcNow = DateTime.UtcNow;
			var link = new GroupInviteLink
			{
				GroupId = groupId,
				// Hex, because the database ignores case when it compares text
				Token = RandomNumberGenerator.GetHexString(32, lowercase: true),
				CreatedByUserId = currentUser.Id,
				CreatedUtc = utcNow,
				ExpiresAtUtc = utcNow.Add(InviteLinkLifetime)
			};
			context.GroupInviteLinks.Add(link);
			await context.SaveChangesAsync(cancellationToken);

			return link;
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<Success, Error<string>>> RevokeInviteLinkAsync(
		Guid groupId,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
			if (!await IsCurrentUserGroupAdminAsync(context, groupId, cancellationToken))
			{
				return new Error<string>("Du har ikke tilladelse til at lukke gruppens invitation.");
			}

			// All of them, in case two admins created one at the same moment
			await context.GroupInviteLinks
				.Where(link => link.GroupId == groupId && link.RevokedUtc == null)
				.ExecuteUpdateAsync(link => link.SetProperty(x => x.RevokedUtc, DateTime.UtcNow), cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	public async Task<OneOf<GroupInviteLinkDto, NotFound>> OpenInviteLinkAsync(
		string token,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var found = await context.GroupInviteLinks
			.AsNoTracking()
			.Where(link => link.Token == token)
			.Select(link => new
			{
				Link = link,
				link.Group.Name,
				link.Group.ShortDescription,
				link.Group.Description,
				link.Group.ProfilePictureUrl,
				MemberCount = link.Group.Memberships.Count(x => x.MembershipStatus == MembershipStatus.Active),
				Membership = link.Group.Memberships.FirstOrDefault(x => x.UserProfileId == currentUser.Id)
			})
			.FirstOrDefaultAsync(cancellationToken);

		if (found is null)
		{
			return new NotFound();
		}

		return new GroupInviteLinkDto
		{
			GroupName = found.Name,
			GroupShortDescription = found.ShortDescription,
			GroupDescription = found.Description,
			GroupProfilePictureUrl = found.ProfilePictureUrl,
			MemberCount = found.MemberCount,
			Status = GroupInviteLinkRules.For(found.Link, found.Membership, DateTime.UtcNow)
		};
	}

	public async Task<OneOf<Success, Error<GroupInviteLinkStatus>, NotFound, Error<string>>> JoinWithInviteLinkAsync(
		string token,
		CancellationToken cancellationToken = default)
	{
		logger.LogFunctionBegan();

		if (currentUser.Id is null)
		{
			return new Error<string>("Du skal være logget ind for at blive medlem.");
		}

		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var link = await context.GroupInviteLinks
				.AsNoTracking()
				.FirstOrDefaultAsync(x => x.Token == token, cancellationToken);
			if (link is null)
			{
				return new NotFound();
			}

			var membership = await context.GroupMemberships
				.AsNoTracking()
				.FirstOrDefaultAsync(x => x.GroupId == link.GroupId && x.UserProfileId == currentUser.Id, cancellationToken);

			var utcNow = DateTime.UtcNow;
			var status = GroupInviteLinkRules.For(link, membership, utcNow);
			if (status is not GroupInviteLinkStatus.CanJoin)
			{
				return new Error<GroupInviteLinkStatus>(status);
			}

			await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

			if (membership is null)
			{
				context.GroupMemberships.Add(new GroupMembership
				{
					GroupId = link.GroupId,
					UserProfileId = currentUser.Id,
					MembershipStatus = MembershipStatus.Active,
					PermissionLevel = PermissionLevel.Write,
					OwnershipLevel = OwnershipLevel.Member,
					UserInitiatedMembership = true,
					CreatedUtc = utcNow,
					LastUpdatedUtc = utcNow
				});
				await context.SaveChangesAsync(cancellationToken);
			}
			else
			{
				var updatedRows = await context.GroupMemberships
					.Where(x => x.GroupId == link.GroupId &&
								x.UserProfileId == currentUser.Id &&
								x.MembershipStatus == membership.MembershipStatus &&
								x.RejectedByGroup == membership.RejectedByGroup)
					.ExecuteUpdateAsync(x => x
						.SetProperty(y => y.MembershipStatus, MembershipStatus.Active)
						// Former admins keep their levels when they leave, but the link only makes ordinary members
						.SetProperty(y => y.PermissionLevel, PermissionLevel.Write)
						.SetProperty(y => y.OwnershipLevel, OwnershipLevel.Member)
						.SetProperty(y => y.UserInitiatedMembership, true)
						.SetProperty(y => y.LastUpdatedUtc, utcNow), cancellationToken);

				if (updatedRows == 0)
				{
					// Changed since it was read, for example rejected by an admin, so check it again
					await transaction.RollbackAsync(cancellationToken);
					return await JoinWithInviteLinkAsync(token, cancellationToken);
				}
			}

			var countedLinks = await context.GroupInviteLinks
				.Where(x => x.Id == link.Id && x.RevokedUtc == null && x.ExpiresAtUtc > utcNow)
				.ExecuteUpdateAsync(x => x.SetProperty(y => y.UseCount, y => y.UseCount + 1), cancellationToken);

			if (countedLinks == 0)
			{
				// Closed since it was read, so undo the join and check it again
				await transaction.RollbackAsync(cancellationToken);
				return await JoinWithInviteLinkAsync(token, cancellationToken);
			}

			await transaction.CommitAsync(cancellationToken);
			JordnaerMetrics.GroupJoinsCounter.Add(1, JordnaerMetrics.JoinedWithLink);

			await ClearInvitationNotificationAsync(link.GroupId, cancellationToken);

			return new Success();
		}
		catch (Exception exception)
		{
			logger.LogException(exception);
			return new Error<string>("Der skete en fejl. Prøv igen senere.");
		}
	}

	private async Task ClearInvitationNotificationAsync(Guid groupId, CancellationToken cancellationToken)
	{
		if (currentUser.Id is null)
		{
			return;
		}

		try
		{
			await inAppNotificationService.MarkSourceAsReadAsync(
				currentUser.Id, NotificationSourceType.GroupInvitation, groupId.ToString(), cancellationToken);
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "Failed to clear invitation notification for group {GroupId}", groupId);
		}
	}

	private Task<bool> IsCurrentUserGroupAdminAsync(JordnaerDbContext context, Guid groupId, CancellationToken cancellationToken) =>
		context.GroupMemberships
			.AsNoTracking()
			.WhereAdministrator()
			.AnyAsync(x => x.GroupId == groupId && x.UserProfileId == currentUser.Id, cancellationToken);

	private static Task<GroupInviteLink?> FindOpenInviteLinkAsync(JordnaerDbContext context, Guid groupId, CancellationToken cancellationToken) =>
		context.GroupInviteLinks
			.AsNoTracking()
			.Where(x => x.GroupId == groupId && x.RevokedUtc == null && x.ExpiresAtUtc > DateTime.UtcNow)
			.OrderByDescending(x => x.CreatedUtc)
			.FirstOrDefaultAsync(cancellationToken);

	private async Task NotifyAdminsOfMembershipRequestAsync(JordnaerDbContext context, Group group, CancellationToken cancellationToken)
	{
		try
		{
			var adminUserIds = await context.GroupMemberships
				.AsNoTracking()
				.WhereAdministrator()
				.Where(x => x.GroupId == group.Id)
				.Select(x => x.UserProfileId)
				.ToListAsync(cancellationToken);

			var userName = currentUser.UserProfile?.DisplayName ?? "En bruger";

			var prefsByUserId = await notificationSettingsService.GetGroupMembershipPreferencesAsync(adminUserIds, cancellationToken);

			var notifications = adminUserIds.Select(adminUserId =>
			{
				var prefs = prefsByUserId.GetValueOrDefault(adminUserId) ?? new GroupNotificationPreferences();
				return inAppNotificationService.SendAsync(new CreateNotificationRequest
				{
					RecipientId = adminUserId,
					Title = $"{userName} vil gerne være med i {group.Name}",
					LinkUrl = $"/groups/{Uri.EscapeDataString(group.Name)}/members",
					Type = NotificationType.GroupMembershipRequest,
					SourceType = NotificationSourceType.GroupMembership,
					SourceId = NotificationSourceType.GroupMembershipId(group.Id, currentUser.Id!),
					SendEmail = prefs.EmailOnGroupMembershipRequest,
					EmailSubject = $"Ny medlemskabsanmodning til {group.Name}",
					EmailBody = EmailContentBuilder.MembershipRequest(appOptions.Value.BaseUrl, group.Name, userName)
				}, cancellationToken);
			}).ToArray();

			await Task.WhenAll(notifications);
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "Failed to send in-app notifications for membership request to group {GroupId}", group.Id);
		}
	}

	private async Task SendGroupInviteNotificationAsync(Group group, string userId, CancellationToken cancellationToken)
	{
		try
		{
			var inviterName = currentUser.UserProfile?.DisplayName ?? "En administrator";
			var prefs = await notificationSettingsService.GetGroupMembershipPreferencesAsync(userId, cancellationToken);

			await inAppNotificationService.SendAsync(new CreateNotificationRequest
			{
				RecipientId = userId,
				Title = $"Du er inviteret til {group.Name}",
				Description = $"Inviteret af {inviterName}",
				ImageUrl = group.ProfilePictureUrl,
				LinkUrl = $"/groups/{Uri.EscapeDataString(group.Name)}",
				Type = NotificationType.GroupInvitation,
				SourceType = NotificationSourceType.GroupInvitation,
				SourceId = group.Id.ToString(),
				SendEmail = prefs.EmailOnGroupInvitation,
				EmailSubject = $"Du er inviteret til {group.Name}",
				EmailBody = EmailContentBuilder.GroupInvite(appOptions.Value.BaseUrl, group.Name, inviterName)
			}, cancellationToken);
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "Failed to send in-app invite notification for group {GroupId} to user {UserId}", group.Id, userId);
		}
	}

	private static string GenerateSecureToken()
	{
		var bytes = new byte[32];
		RandomNumberGenerator.Fill(bytes);
		return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
	}

	private static string HashToken(string token)
	{
		var bytes = Encoding.UTF8.GetBytes(token);
		var hash = SHA256.HashData(bytes);
		return Convert.ToBase64String(hash);
	}
}
