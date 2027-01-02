using FluentAssertions;
using Jordnaer.Consumers;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Chat;
using Jordnaer.Features.Groups;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Tests.Groups;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.Chat;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class GroupChatTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer) : GroupTestBase(sqlServerContainer)
{
	private readonly IHubContext<ChatHub, IChatHub> _chatHub = Substitute.For<IHubContext<ChatHub, IChatHub>>();

	public override async Task DisposeAsync()
	{
		await base.DisposeAsync();

		// Other tests in the collection delete every group in the database, which fails while they have conversations
		await using var context = _sqlServerContainer.CreateContext();
		await context.Chats.Where(chat => chat.GroupId != null).ExecuteDeleteAsync();
	}

	[Fact]
	public async Task Conversation_IsWithEveryAdministrator_AndNobodyElse()
	{
		await AddMembershipAsync(await AddUserAsync(), MembershipStatus.Active);
		await AddMembershipAsync(await AddUserAsync(), MembershipStatus.Left, PermissionLevel.Admin);

		var chatId = await WriteToGroupAsync();

		(await GetParticipantsAsync(chatId)).Should().BeEquivalentTo([_ownerId, _adminId, _applicantId]);
		_chatHub.Clients.Received(1).Users(Arg.Is<IReadOnlyList<string>>(ids =>
			ids.Order().SequenceEqual(new[] { _ownerId, _adminId, _applicantId }.Order())));
	}

	[Fact]
	public async Task Conversation_ShowsTheGroupToThePerson_AndThePersonToTheAdministrators()
	{
		var chatId = await WriteToGroupAsync();

		var forPerson = await GetChatAsync(_applicantId, chatId);
		forPerson!.GetDisplayName(_applicantId).Should().Be(_group.Name);
		forPerson!.GetProfileUrl(_applicantId).Should().Be($"/groups/{_group.Name}");

		var forAdministrator = await GetChatAsync(_adminId, chatId);
		forAdministrator!.GetProfileUrl(_adminId).Should().Be($"/{_applicantId}");
		forAdministrator!.GetGroupDescription(_adminId).Should().Be($"Skriver til {_group.Name}");
	}

	[Fact]
	public async Task SecondFirstMessage_IsAddedToTheSameConversation()
	{
		var chatId = await WriteToGroupAsync("Hej");

		await WriteToGroupAsync("Hej igen");

		(await GetMessagesAsync(_ownerId, chatId)).Should().Equal("Hej", "Hej igen");
	}

	[Fact]
	public async Task TwoFirstMessagesAtTheSameTime_ShareOneConversation()
	{
		var interceptor = new DuringFirstSave(() => WriteToGroupAsync("Lige efter"));

		var chatId = await WriteToGroupAsync("Først", interceptor);
		await interceptor.Started;

		(await GetMessagesAsync(_ownerId, chatId)).Should().BeEquivalentTo("Først", "Lige efter");
		await using var context = _sqlServerContainer.CreateContext();
		(await context.Chats.CountAsync(x => x.GroupId == _group.Id)).Should().Be(1);
	}

	[Fact]
	public async Task AdministratorWhoLeaves_WhileAConversationIsStarted_HasNoAccess()
	{
		var interceptor = new DuringFirstSave(() => MembershipServiceFor(_adminId).LeaveMembership(_group.Name));

		var chatId = await WriteToGroupAsync(interceptor: interceptor);
		await interceptor.Started;

		(await GetMembershipAsync(_adminId)).MembershipStatus.Should().Be(MembershipStatus.Left);
		await ExpectNoAccessAsync(_adminId, chatId);
	}

	[Fact]
	public async Task MemberWhoBecomesAdministrator_WhileAConversationIsStarted_TakesPart()
	{
		var memberId = await AddUserAsync();
		await AddMembershipAsync(memberId, MembershipStatus.Active);
		var interceptor = new DuringFirstSave(() =>
			UpdateMembershipAsync(_ownerId, memberId, MembershipStatus.Active, PermissionLevel.Admin));

		var chatId = await WriteToGroupAsync(interceptor: interceptor);
		await interceptor.Started;

		(await GetParticipantsAsync(chatId)).Should().Contain(memberId);
	}

	[Fact]
	public async Task OverlappingChangesToTheSamePerson_LeaveRightsAndAccessInStep()
	{
		var memberId = await AddUserAsync();
		await AddMembershipAsync(memberId, MembershipStatus.Active);
		var chatId = await WriteToGroupAsync();
		var interceptor = new DuringFirstSave(() =>
			UpdateMembershipAsync(_ownerId, memberId, MembershipStatus.Active, PermissionLevel.Admin));

		await UpdateMembershipAsync(_adminId, memberId, MembershipStatus.Active, PermissionLevel.Write, interceptor);
		await interceptor.Started;

		var isAdministrator = (await GetMembershipAsync(memberId)).PermissionLevel is PermissionLevel.Admin;
		(await GetParticipantsAsync(chatId)).Contains(memberId).Should().Be(isAdministrator);
	}

	[Fact]
	public async Task Database_RefusesASecondConversation_ForTheSamePersonAndGroup()
	{
		await WriteToGroupAsync();
		await using var context = _sqlServerContainer.CreateContext();
		context.Chats.Add(new Jordnaer.Shared.Chat { Id = Guid.NewGuid(), GroupId = _group.Id, GroupContactId = _applicantId });

		var save = () => context.SaveChangesAsync();

		await save.Should().ThrowAsync<DbUpdateException>();
	}

	[Fact]
	public async Task Administrators_CannotWriteToTheirOwnGroup()
	{
		var result = await ChatServiceFor().StartGroupChatAsync(_group.Id, _adminId, "Hej");

		result.IsT1.Should().BeTrue();
	}

	[Fact]
	public async Task Group_WithoutAdministrators_CannotBeWrittenTo()
	{
		await using (var context = _sqlServerContainer.CreateContext())
		{
			await context.GroupMemberships.Where(x => x.GroupId == _group.Id).ExecuteDeleteAsync();
		}

		var result = await ChatServiceFor().StartGroupChatAsync(_group.Id, _applicantId, "Hej");

		result.IsT1.Should().BeTrue();
	}

	[Fact]
	public async Task GroupConversationAndPrivateChat_WithTheSamePeople_AreNeverMixedUp()
	{
		(await UpdateMembershipAsync(_ownerId, _adminId, MembershipStatus.Active, PermissionLevel.Write)).Should().BeTrue();
		var groupChatId = await WriteToGroupAsync();
		string[] people = [_applicantId, _ownerId];
		(await GetParticipantsAsync(groupChatId)).Should().BeEquivalentTo(people);

		(await ChatServiceFor().GetChatByUserIdsAsync(_applicantId, people)).IsT1.Should().BeTrue();

		var privateChatId = await AddPrivateChatAsync(people);
		(await ChatServiceFor().GetChatByUserIdsAsync(_applicantId, people)).AsT0.Should().Be(privateChatId);
		(await ChatServiceFor().GetChatByUserIdsAsync(_ownerId, people)).AsT0.Should().Be(privateChatId);
		(await ChatServiceFor().GetGroupChatAsync(_group.Id, _applicantId)).AsT0.Should().Be(groupChatId);
	}

	[Fact]
	public async Task OldChatNamedAfterAGroup_IsNotUsedAsThePrivateChat()
	{
		string[] people = [_applicantId, _ownerId];
		await AddPrivateChatAsync(people, $"{_group.Name} & Nadia");

		(await ChatServiceFor().GetChatByUserIdsAsync(_applicantId, people)).IsT1.Should().BeTrue();
	}

	[Fact]
	public async Task NewAdministrator_CanReadAndAnswerEarlierQuestions()
	{
		var memberId = await AddUserAsync();
		await AddMembershipAsync(memberId, MembershipStatus.Active);
		var chatId = await WriteToGroupAsync("Er der plads?");
		(await GetChatAsync(memberId, chatId)).Should().BeNull();

		(await UpdateMembershipAsync(_ownerId, memberId, MembershipStatus.Active, PermissionLevel.Admin)).Should().BeTrue();

		(await GetMessagesAsync(memberId, chatId)).Should().Equal("Er der plads?");
		(await SendAsync(memberId, chatId, "Ja")).Should().BeTrue();
		(await GetMessagesAsync(_applicantId, chatId)).Should().Equal("Er der plads?", "Ja");
	}

	[Theory]
	[InlineData(MembershipStatus.Active, PermissionLevel.Write)]
	[InlineData(MembershipStatus.Rejected, PermissionLevel.Admin)]
	public async Task FormerAdministrator_CanNeitherReadNorWrite(MembershipStatus status, PermissionLevel permissionLevel)
	{
		var chatId = await WriteToGroupAsync();
		(await SendAsync(_adminId, chatId, "Hej Nadia")).Should().BeTrue();

		(await UpdateMembershipAsync(_ownerId, _adminId, status, permissionLevel)).Should().BeTrue();

		await ExpectNoAccessAsync(_adminId, chatId);
		// Their answers keep their name
		(await GetChatAsync(_applicantId, chatId))!.GetSender(_adminId).Should().NotBeNull();
	}

	[Fact]
	public async Task AdministratorWhoLeaves_CanNeitherReadNorWrite()
	{
		var chatId = await WriteToGroupAsync();

		(await MembershipServiceFor(_adminId).LeaveMembership(_group.Name)).IsT0.Should().BeTrue();

		await ExpectNoAccessAsync(_adminId, chatId);
	}

	[Fact]
	public async Task FormerAdministrator_LosesTheNotificationsThatQuoteTheConversation()
	{
		var chatId = await WriteToGroupAsync();
		await using (var context = _sqlServerContainer.CreateContext())
		{
			context.Notifications.AddRange(new[] { _adminId, _ownerId }.Select(id => new Notification
			{
				Id = Guid.NewGuid(),
				RecipientId = id,
				Title = "Ny besked",
				Type = NotificationType.ChatMessage,
				SourceType = NotificationSourceType.Chat,
				SourceId = chatId.ToString()
			}));
			await context.SaveChangesAsync();
		}

		await MembershipServiceFor(_adminId).LeaveMembership(_group.Name);

		await using (var context = _sqlServerContainer.CreateContext())
		{
			var notifications = context.Notifications.Where(x => x.SourceId == chatId.ToString());
			(await notifications.Select(x => x.RecipientId).ToListAsync()).Should().Equal(_ownerId);
			// And from the pages they have open
			await _hubContext.Clients.User(_adminId).Received(1).NotificationsDeleted(Arg.Is<List<Guid>>(ids => ids.Count == 1));
			// Other tests in the collection count every notification in the database
			await notifications.ExecuteDeleteAsync();
		}
	}

	[Fact]
	public async Task FormerAdministrator_KeepsTheirOwnConversationWithTheGroup()
	{
		var chatId = await WriteToGroupAsync();
		await AddMembershipAsync(_applicantId, MembershipStatus.Active);
		await UpdateMembershipAsync(_ownerId, _applicantId, MembershipStatus.Active, PermissionLevel.Admin);

		await UpdateMembershipAsync(_ownerId, _applicantId, MembershipStatus.Active, PermissionLevel.Write);

		(await GetChatAsync(_applicantId, chatId)).Should().NotBeNull();
	}

	[Fact]
	public async Task ChangingAnAdministrator_LeavesOtherGroupsAlone()
	{
		var otherGroup = new Group { Id = Guid.NewGuid(), Name = $"{Guid.NewGuid()}", ShortDescription = "En anden" };
		var otherChatId = Guid.NewGuid();
		await using (var context = _sqlServerContainer.CreateContext())
		{
			context.Groups.Add(otherGroup);
			context.Chats.Add(new Jordnaer.Shared.Chat { Id = otherChatId, GroupId = otherGroup.Id, GroupContactId = _applicantId });
			context.UserChats.Add(new UserChat { ChatId = otherChatId, UserProfileId = _adminId });
			await context.SaveChangesAsync();
		}

		await MembershipServiceFor(_adminId).LeaveMembership(_group.Name);

		(await GetParticipantsAsync(otherChatId)).Should().Equal(_adminId);
	}

	[Theory]
	[InlineData(MembershipStatus.Left)]
	[InlineData(MembershipStatus.Rejected)]
	public async Task FormerAdministrator_WhoIsInvitedAgain_IsAnOrdinaryMember(MembershipStatus status)
	{
		var chatId = await WriteToGroupAsync();
		var formerId = await AddUserAsync();
		await AddMembershipAsync(formerId, status, PermissionLevel.Admin);
		(await MembershipServiceFor(_ownerId).InviteUserToGroupAsync(_group.Id, formerId)).IsT0.Should().BeTrue();

		(await MembershipServiceFor(formerId).AcceptGroupInviteAsync(_group.Id)).IsT0.Should().BeTrue();

		(await GetMembershipAsync(formerId)).PermissionLevel.Should().Be(PermissionLevel.Write);
		await ExpectNoAccessAsync(formerId, chatId);
	}

	[Fact]
	public async Task Outsider_CanNeitherReadNorWrite() =>
		await ExpectNoAccessAsync(await AddUserAsync(), await WriteToGroupAsync());

	[Fact]
	public async Task DeletedGroup_LeavesTheConversationUnderItsName()
	{
		var chatId = await WriteToGroupAsync("Hej");

		(await GroupServiceFor(_ownerId).DeleteGroupAsync(_group.Id)).IsT0.Should().BeTrue();

		var chat = await GetChatAsync(_applicantId, chatId);
		chat!.GetDisplayName(_applicantId).Should().Be(_group.Name);
		chat!.GetProfileUrl(_applicantId).Should().BeNull();
		(await GetMessagesAsync(_adminId, chatId)).Should().Equal("Hej");
		(await ChatServiceFor().GetChatByUserIdsAsync(_applicantId, [_applicantId, _ownerId, _adminId])).IsT1.Should().BeTrue();
	}

	[Fact]
	public async Task DeletedAccount_LeavesTheAnswersToTheAdministrators()
	{
		var chatId = await WriteToGroupAsync("Hej");
		await SendAsync(_ownerId, chatId, "Hej Nadia");

		await using (var context = _sqlServerContainer.CreateContext())
		{
			await context.UserProfiles.Where(x => x.Id == _applicantId).ExecuteDeleteAsync();
		}

		(await GetMessagesAsync(_adminId, chatId)).Should().Equal("Hej Nadia");
		var chat = await GetChatAsync(_adminId, chatId);
		chat!.GetDisplayName(_adminId).Should().Be("Tidligere bruger");
		chat!.Group!.Id.Should().Be(_group.Id);

		await MembershipServiceFor(_adminId).LeaveMembership(_group.Name);
		await ExpectNoAccessAsync(_adminId, chatId);
	}

	private async Task ExpectNoAccessAsync(string userId, Guid chatId)
	{
		(await GetChatAsync(userId, chatId)).Should().BeNull();
		(await ChatServiceFor().GetChatMessagesAsync(userId, chatId, 0, int.MaxValue)).IsT1.Should().BeTrue();

		var message = Message(userId, chatId, "Kan I se mig?");
		(await ChatServiceFor().SendMessageAsync(message)).IsT1.Should().BeTrue();
		// Also when the message gets past the service
		await ConsumeAsync(message.ToSendMessage());
		await using var context = _sqlServerContainer.CreateContext();
		(await context.ChatMessages.AnyAsync(x => x.Id == message.Id)).Should().BeFalse();

		_chatHub.Clients.ClearReceivedCalls();
		await ConsumeAsync(Message((await GetParticipantsAsync(chatId)).First(), chatId, "Kun til os").ToSendMessage());
		_chatHub.Clients.Received(1).Users(Arg.Is<IReadOnlyList<string>>(ids => !ids.Contains(userId)));
	}

	/// <summary>
	/// Writes as the person outside the group, and returns their conversation with it.
	/// </summary>
	private async Task<Guid> WriteToGroupAsync(string text = "Hej", IInterceptor? interceptor = null)
	{
		var bus = Substitute.For<IPublishEndpoint>();
		StartChat? startChat = null;
		await bus.Publish(Arg.Do<StartChat>(x => startChat = x), Arg.Any<CancellationToken>());
		(await ChatServiceFor(bus).StartGroupChatAsync(_group.Id, _applicantId, text)).IsT0.Should().BeTrue();

		var consumeContext = Substitute.For<ConsumeContext<StartChat>>();
		consumeContext.Message.Returns(startChat!);
		var forwarded = new List<SendMessage>();
		await consumeContext.Publish(Arg.Do<SendMessage>(forwarded.Add), Arg.Any<CancellationToken>());
		await new StartChatConsumer(CreateContextFactory(interceptor), NullLogger<StartChatConsumer>.Instance, _chatHub,
			Substitute.For<INotificationService>()).Consume(consumeContext);

		foreach (var message in forwarded)
		{
			await ConsumeAsync(message);
		}

		return (await ChatServiceFor().GetGroupChatAsync(_group.Id, _applicantId)).AsT0;
	}

	private async Task<bool> SendAsync(string userId, Guid chatId, string text)
	{
		var message = Message(userId, chatId, text);
		var result = await ChatServiceFor().SendMessageAsync(message);
		await ConsumeAsync(message.ToSendMessage());
		return result.IsT0;
	}

	private async Task ConsumeAsync(SendMessage message)
	{
		var consumeContext = Substitute.For<ConsumeContext<SendMessage>>();
		consumeContext.Message.Returns(message);
		await using var context = _sqlServerContainer.CreateContext();
		await new SendMessageConsumer(context, NullLogger<SendMessageConsumer>.Instance, _chatHub,
			Substitute.For<INotificationService>()).Consume(consumeContext);
	}

	private static ChatMessageDto Message(string userId, Guid chatId, string text) =>
		new() { Id = Guid.NewGuid(), ChatId = chatId, SenderId = userId, Text = text };

	private async Task<bool> UpdateMembershipAsync(string byUserId, string userId, MembershipStatus status, PermissionLevel permissionLevel,
		IInterceptor? interceptor = null) =>
		(await GroupServiceFor(byUserId, interceptor).UpdateMembership(new GroupMembershipDto
		{
			GroupId = _group.Id,
			UserProfileId = userId,
			UserDisplayName = userId,
			MembershipStatus = status,
			PermissionLevel = permissionLevel,
			OwnershipLevel = OwnershipLevel.Member
		}, MembershipStatus.Active)).IsT0;

	private async Task<ChatDto?> GetChatAsync(string userId, Guid chatId) =>
		(await ChatServiceFor().GetChatsAsync(userId)).SingleOrDefault(chat => chat.Id == chatId);

	private async Task<List<string>> GetMessagesAsync(string userId, Guid chatId) =>
		[.. (await ChatServiceFor().GetChatMessagesAsync(userId, chatId, 0, int.MaxValue)).AsT0.Select(x => x.Text)];

	private async Task<List<string>> GetParticipantsAsync(Guid chatId)
	{
		await using var context = _sqlServerContainer.CreateContext();
		return await context.UserChats.Where(x => x.ChatId == chatId).Select(x => x.UserProfileId).ToListAsync();
	}

	private async Task<Guid> AddPrivateChatAsync(IEnumerable<string> userIds, string? displayName = null)
	{
		var chatId = Guid.NewGuid();
		await using var context = _sqlServerContainer.CreateContext();
		context.Chats.Add(new Jordnaer.Shared.Chat { Id = chatId, DisplayName = displayName });
		context.UserChats.AddRange(userIds.Select(id => new UserChat { ChatId = chatId, UserProfileId = id }));
		await context.SaveChangesAsync();
		return chatId;
	}

	private ChatService ChatServiceFor(IPublishEndpoint? bus = null) => new(
		CreateContextFactory(),
		bus ?? Substitute.For<IPublishEndpoint>(),
		Substitute.For<INotificationService>(),
		NullLogger<ChatService>.Instance);
}
