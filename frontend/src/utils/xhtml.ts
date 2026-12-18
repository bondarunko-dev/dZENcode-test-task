export const MAX_TEXT_LENGTH = 10000
export const MAX_XHTML_DEPTH = 32
export const MAX_URL_LENGTH = 2048

export type FormattingTag = 'i' | 'strong' | 'code'

export type XhtmlNode =
  | {
      kind: 'text'
      value: string
    }
  | {
      kind: 'element'
      tag: FormattingTag
      children: XhtmlNode[]
    }
  | {
      kind: 'link'
      href: string
      title: string | undefined
      children: XhtmlNode[]
    }

export type XhtmlResult =
  | {
      valid: true
      nodes: XhtmlNode[]
    }
  | {
      valid: false
      error: string
    }

export function escapeXhtml(value: string): string {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;')
}

export function isSafeHttpUrl(value: string): boolean {
  if (
    !value ||
    value.length > MAX_URL_LENGTH ||
    !/^https?:\/\//i.test(value) ||
    /[\s\\]/u.test(value) ||
    Array.from(value).some(character => {
      const code = character.codePointAt(0) ?? 0

      return code <= 31 || (code >= 127 && code <= 159)
    })
  ) {
    return false
  }

  try {
    const url = new URL(value)

    return (
      (url.protocol === 'http:' ||
        url.protocol === 'https:') &&
      Boolean(url.hostname) &&
      !url.username &&
      !url.password
    )
  } catch {
    return false
  }
}

function isFormattingTag(
  value: string,
): value is FormattingTag {
  return (
    value === 'i' ||
    value === 'strong' ||
    value === 'code'
  )
}

export function parseXhtml(text: string): XhtmlResult {
  if (!text.trim()) {
    return {
      valid: false,
      error: 'Comment text is required.',
    }
  }

  if (text.length > MAX_TEXT_LENGTH) {
    return {
      valid: false,
      error: `Comment must not exceed ${MAX_TEXT_LENGTH} characters.`,
    }
  }

  // Reject DTDs before passing content to the XML parser.
  if (/<!DOCTYPE|<!ENTITY/i.test(text)) {
    return {
      valid: false,
      error: 'DTD and XML entities declarations are not allowed.',
    }
  }

  const document = new DOMParser().parseFromString(
    `<root>${text}</root>`,
    'application/xml',
  )

  const root = document.documentElement

  if (
    document.getElementsByTagName('parsererror').length > 0 ||
    root.nodeName !== 'root' ||
    root.namespaceURI !== null ||
    root.attributes.length !== 0 ||
    document.childNodes.length !== 1
  ) {
    return {
      valid: false,
      error: 'Invalid XHTML. Check tags and escaped characters.',
    }
  }

  let hasVisibleText = false

  function readNodes(
    parent: Node,
    depth: number,
    insideLink: boolean,
  ): XhtmlNode[] {
    const result: XhtmlNode[] = []

    for (const node of Array.from(parent.childNodes)) {
      if (node.nodeType === Node.TEXT_NODE) {
        const value = node.nodeValue ?? ''

        if (value.trim()) {
          hasVisibleText = true
        }

        result.push({
          kind: 'text',
          value,
        })

        continue
      }

      if (node.nodeType !== Node.ELEMENT_NODE) {
        throw new Error('Unsupported XHTML content.')
      }

      if (depth > MAX_XHTML_DEPTH) {
        throw new Error(
          `XHTML nesting must not exceed ${MAX_XHTML_DEPTH} levels.`,
        )
      }

      const element = node as Element
      const tag = element.tagName

      if (
        element.namespaceURI !== null ||
        element.prefix !== null
      ) {
        throw new Error('XML namespaces are not allowed.')
      }

      if (tag !== 'a' && !isFormattingTag(tag)) {
        throw new Error(`XHTML element '${tag}' is not allowed.`)
      }

      for (const attribute of Array.from(element.attributes)) {
        if (
          attribute.namespaceURI !== null ||
          attribute.prefix !== null ||
          tag !== 'a' ||
          !['href', 'title'].includes(attribute.name)
        ) {
          throw new Error(
            `XHTML attribute '${attribute.name}' is not allowed.`,
          )
        }
      }

      if (tag === 'a') {
        if (insideLink) {
          throw new Error('Nested hyperlinks are not allowed.')
        }

        const href = element.getAttribute('href')

        if (href === null || !isSafeHttpUrl(href)) {
          throw new Error(
            'Hyperlinks must contain a valid HTTP or HTTPS URL.',
          )
        }

        result.push({
          kind: 'link',
          href,
          title: element.getAttribute('title') ?? undefined,
          children: readNodes(element, depth + 1, true),
        })
      } else {
        result.push({
          kind: 'element',
          tag,
          children: readNodes(
            element,
            depth + 1,
            insideLink,
          ),
        })
      }
    }

    return result
  }

  try {
    const nodes = readNodes(root, 1, false)

    if (!hasVisibleText) {
      return {
        valid: false,
        error: 'Comment must contain visible text.',
      }
    }

    return {
      valid: true,
      nodes,
    }
  } catch (error: unknown) {
    return {
      valid: false,
      error:
        error instanceof Error
          ? error.message
          : 'Invalid XHTML content.',
    }
  }
}
