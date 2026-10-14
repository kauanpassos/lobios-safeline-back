using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Messages;

[Authorize]
public class ChatHub : Hub
{
    private readonly ICaseRepository _caseRepository;
    private readonly SignalRConnectionManager _connectionManager;

    public ChatHub(ICaseRepository caseRepository, SignalRConnectionManager connectionManager)
    {
        _caseRepository = caseRepository;
        _connectionManager = connectionManager;
    }

    public override Task OnConnectedAsync()
    {
        var userId = Context.User?.GetUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            _connectionManager.AddConnection(userId, Context.ConnectionId);
        }
        return base.OnConnectedAsync();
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

        var existingCase = await _caseRepository.GetByIdAsync(caseId, Context.ConnectionAborted);
        if (existingCase == null)
            throw new HubException("Caso não encontrado.");

        // Regra BOLA/IDOR blindada
        if (!CaseAuthorizationHelper.CanAccessCaseInteractions(Context.User, existingCase))
        {
            throw new HubException("Acesso negado a este caso.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, caseId);
    }

    public async Task LeaveCaseGroup(string caseId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, caseId);
    }
}
