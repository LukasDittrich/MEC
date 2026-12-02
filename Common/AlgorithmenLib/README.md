# AlgorithmenLib

Reusable, domain-independent algorithms for the MEC solution.

## Compatibility-based group selection

The compatibility API can be used whenever a set of items has pairwise compatibility rules.

- `CompatibilityListConverter.ToCompatibilityList` converts a square `bool[,]` matrix into a compatibility list.
- `CompatibleGroupSelector.SelectBestGroup` finds the best group that must contain the first request.
- `true` in the matrix means that two different items may be selected together.
- The matrix must be symmetric. The diagonal is ignored.
- The score counts distinct requests covered by the selected group. Compatible items that were not requested may also be included, but do not increase the score.

Selection order:

1. Maximize the number of requests covered.
2. On equal scores, prefer the group that covers the earliest request in the request list.
3. On equal request coverage, prefer the group containing more items.

The selector uses exhaustive backtracking and is intended for small, fixed item sets.

## Example

```csharp
using AlgorithmenLib.Compatibility;

string[] signals =
[
    "1.11",
    "1.12",
    "1.13"
];

bool[,] matrix =
{
    { false, true,  false },
    { true,  false, true  },
    { false, true,  false }
};

CompatibilityList<string> compatibility =
    CompatibilityListConverter.ToCompatibilityList(signals, matrix);

string[] requests = ["1.11", "1.12"];

GroupSelection<string> selection =
    CompatibleGroupSelector.SelectBestGroup(requests, compatibility);

Console.WriteLine($"Score: {selection.Score}");
Console.WriteLine($"Selected: {string.Join(", ", selection.Group)}");
Console.WriteLine($"Requests covered: {string.Join(", ", selection.MatchedRequests)}");
```

The order of `signals` must match the row and column order of the matrix.
