import {
  useLayoutEffect,
  useRef,
  useState,
} from 'react'

import {
  escapeXhtml,
  MAX_TEXT_LENGTH,
} from '../../utils/xhtml'

import type { FormattingTag } from '../../utils/xhtml'

import CommentToolbar from './CommentToolbar'
import CommentPreview from './CommentPreview'
import LinkDialog from './LinkDialog'

interface CommentEditorProps {
  id: string
  value: string
  disabled: boolean
  invalid: boolean
  describedBy?: string
  onChange: (value: string) => void
}

interface TextSelection {
  start: number
  end: number
}

export default function CommentEditor({
  id,
  value,
  disabled,
  invalid,
  describedBy,
  onChange,
}: CommentEditorProps) {
  const textareaRef = useRef<HTMLTextAreaElement>(null)

  const pendingSelection =
    useRef<TextSelection | null>(null)

  const [linkSelection, setLinkSelection] =
    useState<TextSelection | null>(null)

  const [editorError, setEditorError] =
    useState<string | null>(null)

  useLayoutEffect(() => {
    const selection = pendingSelection.current
    const textarea = textareaRef.current

    if (!selection || !textarea) {
      return
    }

    pendingSelection.current = null

    textarea.focus()

    textarea.setSelectionRange(
      selection.start,
      selection.end,
    )
  })

  function getSelection(): TextSelection {
    const textarea = textareaRef.current

    return {
      start: textarea?.selectionStart ?? value.length,
      end: textarea?.selectionEnd ?? value.length,
    }
  }

  function replaceSelection(
    selection: TextSelection,
    replacement: string,
    nextSelection: TextSelection,
  ): boolean {
    const nextValue =
      value.slice(0, selection.start) +
      replacement +
      value.slice(selection.end)

    if (nextValue.length > MAX_TEXT_LENGTH) {
      setEditorError(
        `Comment must not exceed ${MAX_TEXT_LENGTH} characters.`,
      )

      return false
    }

    setEditorError(null)

    if (nextValue === value) {
      textareaRef.current?.focus()

      textareaRef.current?.setSelectionRange(
        nextSelection.start,
        nextSelection.end,
      )

      return true
    }

    pendingSelection.current = nextSelection

    onChange(nextValue)

    return true
  }

  function applyFormatting(tag: FormattingTag) {
    const selection = getSelection()

    const selectedText = value.slice(
      selection.start,
      selection.end,
    )

    const opening = `<${tag}>`
    const closing = `</${tag}>`

    const start = selection.start + opening.length

    replaceSelection(
      selection,
      opening + selectedText + closing,
      {
        start,
        end: start + selectedText.length,
      },
    )
  }

  function escapeSelection() {
    const selection = getSelection()

    if (selection.start === selection.end) {
      setEditorError('Select the plain text to escape.')
      textareaRef.current?.focus()
      return
    }

    const escaped = escapeXhtml(
      value.slice(selection.start, selection.end),
    )

    replaceSelection(
      selection,
      escaped,
      {
        start: selection.start,
        end: selection.start + escaped.length,
      },
    )
  }

  function openLinkDialog() {
    setEditorError(null)
    setLinkSelection(getSelection())
  }

  function cancelLinkDialog() {
    pendingSelection.current = linkSelection
    setLinkSelection(null)
  }

  function insertLink(href: string, title: string) {
    if (!linkSelection) {
      return
    }

    const selectedText = value.slice(
      linkSelection.start,
      linkSelection.end,
    )

    const linkText = selectedText
      ? selectedText
      : escapeXhtml(href)

    const titleAttribute = title
      ? ` title="${escapeXhtml(title)}"`
      : ''

    const opening =
      `<a href="${escapeXhtml(href)}"${titleAttribute}>`

    const replacement =
      opening + linkText + '</a>'

    const start =
      linkSelection.start + opening.length

    const inserted = replaceSelection(
      linkSelection,
      replacement,
      {
        start,
        end: start + linkText.length,
      },
    )

    if (inserted) {
      setLinkSelection(null)
    }
  }

  return (
    <div className="comment-editor">
      <CommentToolbar
        disabled={disabled || linkSelection !== null}
        onFormat={applyFormatting}
        onLink={openLinkDialog}
        onEscape={escapeSelection}
      />

      {linkSelection !== null && (
        <LinkDialog
          onInsert={insertLink}
          onCancel={cancelLinkDialog}
        />
      )}

      <textarea
        ref={textareaRef}
        id={id}
        name="text"
        rows={5}
        required
        maxLength={MAX_TEXT_LENGTH}
        value={value}
        disabled={disabled}
        readOnly={linkSelection !== null}
        aria-invalid={invalid}
        aria-describedby={describedBy}
        onChange={event => {
          setEditorError(null)
          onChange(event.target.value)
        }}
      />

      <div className="comment-editor-meta">
        <span className="muted-text">
          Allowed tags: a, code, i, strong.
        </span>

        <span className="character-counter">
          {value.length} / {MAX_TEXT_LENGTH}
        </span>
      </div>

      {editorError && (
        <div className="field-error" role="alert">
          {editorError}
        </div>
      )}

      <CommentPreview text={value} />
    </div>
  )
}
