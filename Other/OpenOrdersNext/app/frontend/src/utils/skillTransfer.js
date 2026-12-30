// Skill 导出/导入的纯函数：导出统一为 JSON 包，导入兼容
// 本系统导出的 JSON、技能数组、单个技能对象，以及 .md/.txt
// 提示词文件（含 SKILL.md 的 YAML frontmatter name/description）。

export const SKILL_EXPORT_FORMAT = 'openorders-skills'
export const SKILL_EXPORT_VERSION = 1

export function buildSkillExport(skills, exportedAt = new Date()) {
  return {
    format: SKILL_EXPORT_FORMAT,
    version: SKILL_EXPORT_VERSION,
    exported_at: exportedAt.toISOString(),
    skills: (skills || []).map((s) => ({
      name: String(s.name || '').trim(),
      content: String(s.content || ''),
      enabled: s.enabled === true || s.enabled === 1,
    })),
  }
}

function normalizeSkill(raw, fallbackName = '') {
  if (!raw || typeof raw !== 'object') return null
  const name = String(raw.name || raw.title || fallbackName || '').trim()
  const content = String(
    raw.content ?? raw.prompt ?? raw.system_prompt ?? raw.text ?? '',
  )
  if (!name || !content.trim()) return null
  return {
    name,
    content,
    enabled: raw.enabled === undefined
      ? true
      : raw.enabled === true || raw.enabled === 1 || raw.enabled === 'true',
  }
}

export function parseSkillJson(text) {
  const data = JSON.parse(text)
  let list = null
  if (Array.isArray(data)) list = data
  else if (data && Array.isArray(data.skills)) list = data.skills
  else if (data && typeof data === 'object') list = [data]
  if (!list) throw new Error('JSON 里没有找到 Skill 列表')
  const skills = list.map((item) => normalizeSkill(item)).filter(Boolean)
  if (!skills.length) throw new Error('JSON 里没有有效的 Skill（需要 name 和 content）')
  return skills
}

// 解析 .md/.txt：支持 SKILL.md 式 frontmatter，name 取 frontmatter
// 的 name、否则用文件名；description 若正文未包含则拼到正文前面，
// 避免导入后丢失触发说明。
export function parseSkillText(text, fileName = '') {
  let body = String(text || '')
  let name = ''
  let description = ''
  const fm = body.match(/^---\r?\n([\s\S]*?)\r?\n---\r?\n?/)
  if (fm) {
    for (const line of fm[1].split(/\r?\n/)) {
      const m = line.match(/^(name|description)\s*:\s*(.*)$/i)
      if (!m) continue
      const value = m[2].trim().replace(/^["']|["']$/g, '')
      if (m[1].toLowerCase() === 'name') name = value
      else description = value
    }
    body = body.slice(fm[0].length)
  }
  if (!name) {
    name = fileName.replace(/\.[^.]+$/, '').trim()
    if (name.toLowerCase() === 'skill') name = ''
  }
  let content = body.trim()
  if (description && !content.includes(description)) {
    content = content ? `${description}\n\n${content}` : description
  }
  const skill = normalizeSkill({ name, content, enabled: true })
  if (!skill) {
    throw new Error('文件里没有有效的 Skill（需要名称和提示词内容）')
  }
  return [skill]
}

export function parseSkillFile(text, fileName = '') {
  const lower = fileName.toLowerCase()
  if (lower.endsWith('.json')) return parseSkillJson(text)
  if (lower.endsWith('.md') || lower.endsWith('.markdown')
      || lower.endsWith('.txt')) {
    return parseSkillText(text, fileName)
  }
  // 无扩展名时按内容猜：像 JSON 就按 JSON，否则按文本
  const head = String(text || '').trimStart()
  if (head.startsWith('{') || head.startsWith('[')) return parseSkillJson(text)
  return parseSkillText(text, fileName)
}

// 导入去重计划：与现有同名同内容跳过；同名不同内容改名
// 「名称 (导入)」「名称 (导入2)」…，不覆盖现有 Skill。
export function planSkillImport(incoming, existing) {
  const byName = new Map()
  for (const s of existing || []) {
    byName.set(String(s.name || '').trim(), String(s.content || ''))
  }
  const toCreate = []
  let skipped = 0
  let renamed = 0
  for (const skill of incoming || []) {
    const name = String(skill.name || '').trim()
    const content = String(skill.content || '')
    if (!name || !content.trim()) {
      skipped += 1
      continue
    }
    if (byName.get(name) === content) {
      skipped += 1
      continue
    }
    let finalName = name
    if (byName.has(name)) {
      let i = 1
      do {
        finalName = i === 1 ? `${name} (导入)` : `${name} (导入${i})`
        i += 1
      } while (byName.has(finalName) && byName.get(finalName) !== content)
      if (byName.get(finalName) === content) {
        skipped += 1
        continue
      }
      renamed += 1
    }
    byName.set(finalName, content)
    toCreate.push({ ...skill, name: finalName, content })
  }
  return { toCreate, skipped, renamed }
}
