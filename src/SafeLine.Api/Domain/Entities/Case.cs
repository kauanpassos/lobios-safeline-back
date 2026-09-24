using Google.Cloud.Firestore;
using System.Collections.Generic;
using System;

namespace SafeLine.Api.Domain.Entities;

public static class CaseStatus
{
    public const string Recebido = "Recebido";
    public const string EmAnalise = "Em análise";
    public const string EmInvestigacao = "Em investigação";
    public const string AguardandoInformacoes = "Aguardando informações";
    public const string Resolvido = "Resolvido";
    public const string Encerrado = "Encerrado";

    public static readonly IReadOnlyDictionary<string, string[]> ValidTransitions = new Dictionary<string, string[]>
    {
        { Recebido, new[] { EmAnalise } },
        { EmAnalise, new[] { EmInvestigacao, AguardandoInformacoes, Resolvido } },
        { EmInvestigacao, new[] { AguardandoInformacoes, Resolvido } },
        { AguardandoInformacoes, new[] { EmAnalise, EmInvestigacao, Resolvido } },
        { Resolvido, new[] { Encerrado } },
        { Encerrado, Array.Empty<string>() }
    };
}

public static class CasePriority
{
    public const string NaoClassificada = "Não Classificada";
    public const string Baixa = "Baixa";
    public const string Media = "Média";
    public const string Alta = "Alta";
    public const string Critica = "Crítica";

    public static readonly HashSet<string> All = new() 
    { NaoClassificada, Baixa, Media, Alta, Critica };
}

[FirestoreData]
public class Case
{
    [FirestoreDocumentId]
    public string Id { get; private set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string CategoryId { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string Category { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string Title { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string Content { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string Description { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string PublicProtocolHash { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string Status { get; private set; } = CaseStatus.Recebido;

    [FirestoreProperty]
    public string Priority { get; private set; } = CasePriority.NaoClassificada;

    [FirestoreProperty]
    public string CreatedAtWindow { get; private set; } = string.Empty;

    [FirestoreProperty]
    public string? UserId { get; private set; }

    [FirestoreProperty]
    public List<string> AssignedUserIds { get; private set; } = new();

    [FirestoreProperty]
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    // Construtor vazio necessário para o Firestore SDK
    public Case() { }

    public static Case Create(string title, string content, string categoryId, string category, string? userId, string protocolHash, string createdAtWindow)
    {
        return new Case
        {
            Title = title,
            Content = content,
            CategoryId = categoryId,
            Category = category,
            UserId = userId,
            PublicProtocolHash = protocolHash,
            CreatedAtWindow = createdAtWindow,
            Status = CaseStatus.Recebido,
            Priority = CasePriority.NaoClassificada,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public void ChangeStatus(string newStatus)
    {
        if (Status == CaseStatus.Encerrado)
            throw new InvalidOperationException("Denúncias encerradas não podem ter seu status alterado.");

        if (!CaseStatus.ValidTransitions.ContainsKey(Status) || !Array.Exists(CaseStatus.ValidTransitions[Status], s => s == newStatus))
            throw new InvalidOperationException($"Transição inválida de '{Status}' para '{newStatus}'.");

        Status = newStatus;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangePriority(string newPriority)
    {
        if (Status == CaseStatus.Encerrado)
            throw new InvalidOperationException("Não é possível alterar a prioridade de uma denúncia encerrada.");

        if (!CasePriority.All.Contains(newPriority))
            throw new ArgumentException("Prioridade inválida.", nameof(newPriority));

        Priority = newPriority;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Close()
    {
        if (Status != CaseStatus.Resolvido)
            throw new InvalidOperationException("A denúncia só pode ser encerrada se estiver com status 'Resolvido'.");

        Status = CaseStatus.Encerrado;
        UpdatedAt = DateTime.UtcNow;
    }

    public void AssignUsers(List<string> userIds)
    {
        if (Status == CaseStatus.Encerrado)
            throw new InvalidOperationException("Não é possível atribuir usuários a uma denúncia encerrada.");

        AssignedUserIds = userIds ?? new List<string>();
        UpdatedAt = DateTime.UtcNow;
    }
}
