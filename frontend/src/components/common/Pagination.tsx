interface PaginationProps {
  page: number
  totalPages: number
  totalCount: number
  onPageChange: (page: number) => void
}

export default function Pagination({
  page,
  totalPages,
  totalCount,
  onPageChange,
}: PaginationProps) {
  if (totalPages === 0) {
    return null
  }

  const firstVisiblePage = Math.max(
    1,
    Math.min(page - 2, totalPages - 4),
  )

  const lastVisiblePage = Math.min(
    totalPages,
    firstVisiblePage + 4,
  )

  const pages = Array.from(
    { length: lastVisiblePage - firstVisiblePage + 1 },
    (_, index) => firstVisiblePage + index,
  )

  return (
    <nav className="pagination" aria-label="Comments pagination">
      <span className="pagination-summary">
        {totalCount.toLocaleString()} comments
      </span>

      <div className="pagination-buttons">
        <button
          type="button"
          disabled={page <= 1}
          onClick={() => onPageChange(1)}
          aria-label="First page"
        >
          First
        </button>

        <button
          type="button"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          aria-label="Previous page"
        >
          Prev
        </button>

        {pages.map(pageNumber => (
          <button
            key={pageNumber}
            type="button"
            className={
              pageNumber === page
                ? 'pagination-active'
                : undefined
            }
            aria-current={
              pageNumber === page ? 'page' : undefined
            }
            onClick={() => onPageChange(pageNumber)}
          >
            {pageNumber}
          </button>
        ))}

        <button
          type="button"
          disabled={page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          aria-label="Next page"
        >
          Next
        </button>

        <button
          type="button"
          disabled={page >= totalPages}
          onClick={() => onPageChange(totalPages)}
          aria-label="Last page"
        >
          Last
        </button>
      </div>

      <span className="pagination-summary">
        Page {page} of {totalPages}
      </span>
    </nav>
  )
}
