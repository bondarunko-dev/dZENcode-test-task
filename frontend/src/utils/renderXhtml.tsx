import { createElement } from 'react'
import type { ReactNode } from 'react'

import type { XhtmlNode } from './xhtml'

export function renderXhtmlNodes(
  nodes: XhtmlNode[],
): ReactNode[] {
  return nodes.map((node, index) => {
    if (node.kind === 'text') {
      return node.value
    }

    const children = renderXhtmlNodes(node.children)

    if (node.kind === 'link') {
      return (
        <a
          key={index}
          href={node.href}
          title={node.title}
          target="_blank"
          rel="noopener noreferrer"
        >
          {children}
        </a>
      )
    }

    return createElement(
      node.tag,
      { key: index },
      children,
    )
  })
}
