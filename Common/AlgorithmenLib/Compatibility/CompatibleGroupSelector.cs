namespace AlgorithmenLib.Compatibility;

/// <summary>
/// Result of selecting a compatible group for a request list.
/// Score is the number of distinct requested items included in the group.
/// </summary>
public sealed class GroupSelection<T> where T : notnull
{
    internal GroupSelection(IReadOnlyList<T> group, IReadOnlyList<T> matchedRequests)
    {
        Group = group.ToArray();
        MatchedRequests = matchedRequests.ToArray();
    }

    /// <summary>All selected items, including compatible items that were not requested.</summary>
    public IReadOnlyList<T> Group { get; }

    /// <summary>Requests satisfied by this group, in request-list order.</summary>
    public IReadOnlyList<T> MatchedRequests { get; }

    public int Score => MatchedRequests.Count;
}

/// <summary>
/// Finds the best compatible group containing the first request.
/// It maximizes the number of requests covered, then prefers groups covering
/// earlier requests, and finally adds as many compatible extra items as possible.
/// </summary>
/// <remarks>
/// This uses exhaustive backtracking. Its search space is exponential in the
/// number of items in the compatibility list, so it is intended for small,
/// fixed sets such as a traffic-light layout.
/// </remarks>
public static class CompatibleGroupSelector
{
    public static GroupSelection<T> SelectBestGroup<T>(
        IReadOnlyList<T> requests,
        CompatibilityList<T> compatibility) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(compatibility);

        // Repeated entries for the same item represent one request for scoring.
        var requestOrder = new List<T>();
        var seenRequests = new HashSet<T>();

        foreach (T request in requests)
        {
            if (!compatibility.Contains(request))
                throw new ArgumentException(
                    $"Request '{request}' is not part of the compatibility list.",
                    nameof(requests));

            if (seenRequests.Add(request))
                requestOrder.Add(request);
        }

        if (requestOrder.Count == 0)
            return new GroupSelection<T>(Array.Empty<T>(), Array.Empty<T>());

        T firstRequest = requestOrder[0];
        T[] candidates = compatibility.Items
            .Where(item => !EqualityComparer<T>.Default.Equals(item, firstRequest))
            .ToArray();

        var currentGroup = new List<T> { firstRequest };
        List<T> bestGroup = new(currentGroup);
        List<T> bestMatchedRequests = new() { firstRequest };

        void EvaluateCurrentGroup()
        {
            var currentSet = new HashSet<T>(currentGroup);
            List<T> matched = requestOrder.Where(currentSet.Contains).ToList();

            if (IsBetter(matched, currentGroup, bestMatchedRequests, bestGroup, requestOrder))
            {
                bestMatchedRequests = matched;
                bestGroup = new List<T>(currentGroup);
            }
        }

        void Search(int candidateIndex)
        {
            EvaluateCurrentGroup();

            if (candidateIndex >= candidates.Length)
                return;

            T candidate = candidates[candidateIndex];

            // Include this item only if it is compatible with every item already selected.
            bool canInclude = currentGroup.All(existing =>
                compatibility.CanCombine(existing, candidate));

            if (canInclude)
            {
                currentGroup.Add(candidate);
                Search(candidateIndex + 1);
                currentGroup.RemoveAt(currentGroup.Count - 1);
            }

            // Also explore the branch in which this item is not selected.
            Search(candidateIndex + 1);
        }

        Search(0);
        return new GroupSelection<T>(bestGroup, bestMatchedRequests);
    }

    private static bool IsBetter<T>(
        IReadOnlyList<T> candidateMatches,
        IReadOnlyList<T> candidateGroup,
        IReadOnlyList<T> bestMatches,
        IReadOnlyList<T> bestGroup,
        IReadOnlyList<T> requestOrder) where T : notnull
    {
        if (candidateMatches.Count != bestMatches.Count)
            return candidateMatches.Count > bestMatches.Count;

        // Equal score: prefer the group that covers the earliest pending request.
        var candidateSet = new HashSet<T>(candidateMatches);
        var bestSet = new HashSet<T>(bestMatches);

        foreach (T request in requestOrder)
        {
            bool candidateHas = candidateSet.Contains(request);
            bool bestHas = bestSet.Contains(request);

            if (candidateHas != bestHas)
                return candidateHas;
        }

        // Equal request coverage: include as many compatible extra items as possible.
        return candidateGroup.Count > bestGroup.Count;
    }
}
