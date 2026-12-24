export function formatDate(value: string) {
  if (!value) return '—'
  const utc = /(?:Z|[+-]\d\d:\d\d)$/i.test(value) ? value : `${value}Z`
  const date = new Date(utc)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('zh-CN', { year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' })
}