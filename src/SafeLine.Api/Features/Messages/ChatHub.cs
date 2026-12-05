using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;
using System.Security.Claims;

namespace SafeLine.Api.Features.Messages;

[Authorize]
public class ChatHub : Hub
{
    private readonly ICaseRepository _caseRepository;
    private readonly AuthorizationVersionValidator _authorizationVersionValidator;
    private readonly SignalRConnectionManager _connectionManager;

    public ChatHub(
        ICaseRepository caseRepository,
        AuthorizationVersionValidator authorizationVersionValidator,
        SignalRConnectionManager connectionManager)
    {
        _caseRepository = caseRepository;
        _authorizationVersionValidator = authorizationVersionValidator;
        _connectionManager = connectionManager;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.GetUserId();
        var tokenVersion = Context.User?.FindFirstValue(
            ApplicationAuthorization.AuthorizationVersionClaimType);
        if (string.IsNullOrWhiteSpace(userId) ||
            await _authorizationVersionValidator.GetCurrentUserAsync(
                userId,
                tokenVersion,
                Context.ConnectionAborted) is null)
        {
            Context.Abort();
            return;
        }

        _connectionManager.AddConnection(userId, Context.ConnectionId);
        if (await _authorizationVersionValidator.GetCurrentUserAsync(
                userId,
                tokenVersion,
                Context.ConnectionAborted) is null)
        {
            _connectionManager.RemoveConnection(userId, Context.ConnectionId);
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.User?.GetUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            _connectionManager.RemoveConnection(userId, Context.ConnectionId);
        }
        return base.OnDisconnectedAsync(exception);
    }

    public async Task JoinCaseGroup(string caseId)
    {
        if (Context.User == null)
            throw new HubException("Usuário não autenticado.");

        var userId = Context.User.GetUserId();
        var tokenVersion = Context.User.FindFirstValue(ApplicationAuthorization.AuthorizationVersionClaimType);
        var user = await _authorizationVersionValidator.GetCurrentUserAsync(
            userId,
            tokenVersion,
            Context.ConnectionAborted);
        if (user is null)
        {
            Context.Abort();
            throw new HubException("Sua autorização foi revogada. Reconecte-se.");
        }

        var existingCase = await _caseRepository.GetByIdAsync(caseId, Context.ConnectionAborted);
        if (existingCase == null)
            throw new HubException("Caso não encontrado.");

        if (!CaseAuthorizationHelper.CanAccessCaseInteractions(Context.User, existingCase))
        {
            throw new HubException("Acesso negado a este caso.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, caseId);
        _connectionManager.AddToGroup(Context.ConnectionId, caseId);

        var versionIsCurrent = false;
        try
        {
            versionIsCurrent = await _authorizationVersionValidator.GetCurrentUserAsync(
                userId,
                tokenVersion,
                Context.ConnectionAborted) is not null;
        }
        finally
        {
            if (!versionIsCurrent)
            {
                await Groups.RemoveFromGroupAsync(
                    Context.ConnectionId,
                    caseId,
                    CancellationToken.None);
                _connectionManager.RemoveFromGroup(Context.ConnectionId, caseId);
            }
        }

        if (!versionIsCurrent)
        {
            Context.Abort();
            throw new HubException("Sua autorização foi revogada. Reconecte-se.");
        }
    }

    public async Task LeaveCaseGroup(string caseId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, caseId);
        _connectionManager.RemoveFromGroup(Context.ConnectionId, caseId);
    }
}
