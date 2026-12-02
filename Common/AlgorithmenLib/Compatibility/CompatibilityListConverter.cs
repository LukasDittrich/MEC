namespace AlgorithmenLib.Compatibility;

/// <summary>Converts a two-dimensional compatibility matrix into a CompatibilityList.</summary>
public static class CompatibilityListConverter
{
    /// <param name="items">
    /// Item represented by each matrix row and column. The order must match the matrix.
    /// </param>
    /// <param name="matrix">
    /// A square matrix where true means that the row item and column item may be combined.
    /// The diagonal is ignored.
    /// </param>
    public static CompatibilityList<T> ToCompatibilityList<T>(
        IReadOnlyList<T> items,
        bool[,] matrix) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(matrix);

        int rowCount = matrix.GetLength(0);
        int columnCount = matrix.GetLength(1);

        if (rowCount != columnCount)
            throw new ArgumentException("The compatibility matrix must be square.", nameof(matrix));

        if (items.Count != rowCount)
            throw new ArgumentException(
                "The number of items must match the number of matrix rows and columns.",
                nameof(items));

        var itemSet = new HashSet<T>();
        foreach (T item in items)
        {
            if (item is null)
                throw new ArgumentException("Items cannot contain null.", nameof(items));

            if (!itemSet.Add(item))
                throw new ArgumentException("Items must be unique.", nameof(items));
        }

        // A compatibility relation must be symmetric. Catch matrix mistakes early.
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = row + 1; column < columnCount; column++)
            {
                if (matrix[row, column] != matrix[column, row])
                {
                    throw new ArgumentException(
                        $"The matrix is not symmetric at [{row}, {column}] and [{column}, {row}].",
                        nameof(matrix));
                }
            }
        }

        var compatibleItems = new Dictionary<T, HashSet<T>>();

        for (int row = 0; row < rowCount; row++)
        {
            var compatible = new HashSet<T>();

            for (int column = 0; column < columnCount; column++)
            {
                if (row != column && matrix[row, column])
                    compatible.Add(items[column]);
            }

            compatibleItems.Add(items[row], compatible);
        }

        return new CompatibilityList<T>(items, compatibleItems);
    }
}
