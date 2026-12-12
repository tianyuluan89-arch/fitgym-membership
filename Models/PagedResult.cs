namespace FitGym.Models
{
    /// <summary>
    /// One page of a list plus the numbers a client needs to build a pager.
    /// Returning a bare array gave the caller no way to know how much data was
    /// left, so a list endpoint could only be used by fetching everything.
    /// </summary>
    public class PagedResult<T>
    {
        public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
        public int Page { get; init; }
        public int PageSize { get; init; }
        public int TotalCount { get; init; }

        public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
        public bool HasNext => Page < TotalPages;
        public bool HasPrevious => Page > 1;
    }
}