import type { FormattingTag } from '../../utils/xhtml'

interface CommentToolbarProps {
  disabled: boolean
  onFormat: (tag: FormattingTag) => void
  onLink: () => void
  onEscape: () => void
}

export default function CommentToolbar({
  disabled,
  onFormat,
  onLink,
  onEscape,
}: CommentToolbarProps) {
  return (
    <div
      className="comment-editor-toolbar"
      role="group"
      aria-label="Comment formatting"
    >
      <button
        type="button"
        className="secondary-button"
        title="Italic"
        aria-label="Italic"
        disabled={disabled}
        onMouseDown={event => event.preventDefault()}
        onClick={() => onFormat('i')}
      >
        <i>[i]</i>
      </button>

      <button
        type="button"
        className="secondary-button"
        title="Bold"
        aria-label="Bold"
        disabled={disabled}
        onMouseDown={event => event.preventDefault()}
        onClick={() => onFormat('strong')}
      >
        <strong>[strong]</strong>
      </button>

      <button
        type="button"
        className="secondary-button"
        title="Code"
        aria-label="Code"
        disabled={disabled}
        onMouseDown={event => event.preventDefault()}
        onClick={() => onFormat('code')}
      >
        <code>[code]</code>
      </button>

      <button
        type="button"
        className="secondary-button"
        title="Insert hyperlink"
        aria-label="Insert hyperlink"
        disabled={disabled}
        onMouseDown={event => event.preventDefault()}
        onClick={onLink}
      >
        [a]
      </button>

      <button
        type="button"
        className="secondary-button"
        title="Escape selected plain text"
        disabled={disabled}
        onMouseDown={event => event.preventDefault()}
        onClick={onEscape}
      >
        Escape text
      </button>
    </div>
  )
}
