using System.Collections.Concurrent;

namespace SafeLine.Api.Infrastructure.Security;

public class SignalRConnectionManager
{
    private readonly ConcurrentDictionary<string, HashSet<string>> _userConnections = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connectionGroups = new();

    public void AddConnection(string userId, string connectionId)
    {
        var connections = _userConnections.GetOrAdd(userId, _ => new HashSet<string>());
        lock (connections)
        {
            connections.Add(connectionId);
        }
    }

    public void RemoveConnection(string userId, string connectionId)
    {
        _connectionGroups.TryRemove(connectionId, out _);
        if (_userConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                connections.Remove(connectionId);
                if (connections.Count == 0)
                {
                    _userConnections.TryRemove(userId, out _);
                }
            }
        }
    }

    public IEnumerable<string> GetConnections(string userId)
    {
        if (_userConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                return connections.ToList();
            }
        }
        return Enumerable.Empty<string>();
    }

    public void AddToGroup(string connectionId, string groupName) =>
        _connectionGroups.GetOrAdd(connectionId, _ => new ConcurrentDictionary<string, byte>())
            .TryAdd(groupName, 0);

    public void RemoveFromGroup(string connectionId, string groupName)
    {
        if (_connectionGroups.TryGetValue(connectionId, out var groups))
        {
            groups.TryRemove(groupName, out _);
        }
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> GetUserGroupMemberships(string userId)
    {
        var memberships = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var connectionId in GetConnections(userId))
        {
            if (_connectionGroups.TryGetValue(connectionId, out var groups))
            {
                memberships[connectionId] = groups.Keys.ToArray();
            }
        }

        return memberships;
    }
}
