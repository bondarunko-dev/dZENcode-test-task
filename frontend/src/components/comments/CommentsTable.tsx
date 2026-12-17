import {
  CommentSortField,
  SortDirection,
} from '../../models/comment'

import type {
  CommentDto,
  CommentsQuery,
} from '../../models/comment'

import CommentRow from './CommentRow'

interface CommentsTableProps {
  comments: readonly CommentDto[]
  query: CommentsQuery
  onSort: (field: CommentSortField) => void
}

const SORTABLE_COLUMNS = [
  {
    label: 'User name',
    field: CommentSortField.UserName,
  },
  {
    label: 'Email',
    field: CommentSortField.Email,
  },
  {
    label: 'Date',
    field: CommentSortField.CreatedAt,
  },
] as const

export default function CommentsTable({
  comments,
  query,
  onSort,
}: CommentsTableProps) {
  const ascending =
    query.sortDirection === SortDirection.Asc

  function handleMobileSort(value: string) {
    const field = SORTABLE_COLUMNS.find(
      column => String(column.field) === value,
    )?.field

    if (field !== undefined && field !== query.sortBy) {
      onSort(field)
    }
  }

  return (
    <>
      <div className="mobile-sort-toolbar">
        <label htmlFor="mobile-sort-field">
          Sort by
        </label>

        <select
          id="mobile-sort-field"
          value={query.sortBy}
          onChange={event =>
            handleMobileSort(event.target.value)
          }
        >
          {SORTABLE_COLUMNS.map(column => (
            <option
              key={column.field}
              value={column.field}
            >
              {column.label}
            </option>
          ))}
        </select>

        <button
          type="button"
          className="secondary-button"
          aria-label={
            ascending
              ? 'Change to descending order'
              : 'Change to ascending order'
          }
          onClick={() => onSort(query.sortBy)}
        >
          {ascending ? 'ASC \u2191' : 'DESC \u2193'}
        </button>
      </div>

      <div className="comments-table-container">
        <table
          className="comments-table"
          aria-label="Comments"
          role="table"
        >
          <thead role="rowgroup">
            <tr role="row">
              {SORTABLE_COLUMNS.map(column => {
                const active =
                  query.sortBy === column.field

                return (
                  <th
                    key={column.field}
                    scope="col"
                    role="columnheader"
                    aria-sort={
                      active
                        ? ascending
                          ? 'ascending'
                          : 'descending'
                        : undefined
                    }
                  >
                    <button
                      type="button"
                      className="sort-button"
                      onClick={() => onSort(column.field)}
                    >
                      {column.label}

                      <span aria-hidden="true">
                        {active
                          ? ascending
                            ? ' \u2191'
                            : ' \u2193'
                          : ' \u2195'}
                      </span>
                    </button>
                  </th>
                )
              })}

              <th scope="col" role="columnheader">
                Comment
              </th>
            </tr>
          </thead>

          <tbody role="rowgroup">
            {comments.map(comment => (
              <CommentRow
                key={comment.id}
                comment={comment}
              />
            ))}

            {comments.length === 0 && (
              <tr role="row">
                <td
                  colSpan={4}
                  className="empty-state"
                  role="cell"
                >
                  No comments found.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </>
  )
}
