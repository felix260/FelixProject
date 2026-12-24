export interface Admin { id: number; userName: string }
export interface LoginResponse { accessToken: string; tokenType: string; expiresAtUtc: string }
export interface Task { id: number; title: string; description: string; isCompleted: boolean; createdAtUtc: string; updatedAtUtc: string }
export interface TaskInput { title: string; description: string; isCompleted: boolean }
export interface TaskPage { items: Task[]; total: number; page: number; pageSize: number }

export class ApiError extends Error { constructor(message: string, public status = 0) { super(message) } }

export async function request<T>(path: string, options: RequestInit = {}, token?: string): Promise<T> {
  const headers = new Headers(options.headers)
  if (options.body) headers.set('Content-Type', 'application/json')
  if (token) headers.set('Authorization', `Bearer ${token}`)
  let response: Response
  try { response = await fetch(path, { ...options, headers }) }
  catch { throw new ApiError('无法连接服务器，请检查网络或后端服务。') }
  if (!response.ok) {
    if (response.status === 401 && token) window.dispatchEvent(new Event('felix:unauthorized'))
    let message = ''
    try { const body = await response.json(); message = body.message || body.title || '' } catch { /* 响应可能没有正文 */ }
    if (response.status === 401 && token) message = '登录已失效，请重新登录。'
    else if (response.status === 401) message = message || '用户名或密码错误。'
    else if (response.status === 429) message = '请求过于频繁，请稍后再试。'
    else if (response.status >= 500) message = '服务器暂时不可用，请稍后再试。'
    throw new ApiError(message || `请求失败（${response.status}）。`, response.status)
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

export const taskApi = {
  list: (token: string, page = 1, pageSize = 10) => request<TaskPage>(`/api/tasks?page=${page}&pageSize=${pageSize}`, {}, token),
  create: (token: string, data: TaskInput) => request<Task>('/api/tasks', { method: 'POST', body: JSON.stringify(data) }, token),
  update: (token: string, id: number, data: TaskInput) => request<Task>(`/api/tasks/${id}`, { method: 'PUT', body: JSON.stringify(data) }, token),
  delete: (token: string, id: number) => request<void>(`/api/tasks/${id}`, { method: 'DELETE' }, token),
}