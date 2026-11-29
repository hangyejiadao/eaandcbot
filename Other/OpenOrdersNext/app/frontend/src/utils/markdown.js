// 把 Markdown 文本渲染成可直接 v-html 的安全 HTML:
// marked 渲染 + highlight.js 代码高亮 + DOMPurify 消毒。
// 代码块统一包一层结构:头部条(语言名 + 「复制」按钮 .code-copy-btn)
// + pre>code.hljs,复制按钮的点击由消息区容器做事件委托处理。
import { Marked } from 'marked'
import hljs from 'highlight.js/lib/common'
import DOMPurify from 'dompurify'

function escapeHtml(s) {
  return String(s)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
}

const renderer = {
  code({ text, lang }) {
    const language = (lang || '').trim().split(/\s+/)[0].toLowerCase()
    let highlighted
    let label
    if (language && hljs.getLanguage(language)) {
      highlighted = hljs.highlight(text, { language }).value
      label = language
    } else {
      // 未知/未标注语言:纯文本转义,不猜语言
      highlighted = escapeHtml(text)
      label = language || 'text'
    }
    return '<div class="code-block">'
      + '<div class="code-block-head">'
      + `<span class="code-lang">${escapeHtml(label)}</span>`
      + '<button type="button" class="code-copy-btn">复制</button>'
      + '</div>'
      + `<pre><code class="hljs language-${escapeHtml(label)}">`
      + `${highlighted}</code></pre>`
      + '</div>'
  },
}

const marked = new Marked({ breaks: true })
marked.use({ renderer })

// 流式生成时内容不断变长,同一文本重复渲染很常见(历史消息),
// 做一层小缓存:键为原文,最多留最近 100 条。
const cache = new Map()
const CACHE_LIMIT = 100

export function renderMarkdown(text) {
  const source = String(text ?? '')
  const hit = cache.get(source)
  if (hit !== undefined) {
    return hit
  }
  const html = DOMPurify.sanitize(marked.parse(source))
  if (cache.size >= CACHE_LIMIT) {
    cache.delete(cache.keys().next().value)
  }
  cache.set(source, html)
  return html
}
