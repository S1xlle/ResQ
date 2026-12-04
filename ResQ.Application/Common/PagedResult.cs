namespace ResQ.Application.Common;

// One page of results + numbers to build "page 1, 2, 3..." buttons.
public record PagedResult<T>(IList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
