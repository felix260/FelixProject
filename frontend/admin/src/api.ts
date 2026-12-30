export interface Admin { id: number; userName: string; displayName?: string; departmentId?: number | null; permissions?: string[]; menuPaths?: string[] }
export interface LoginResponse { accessToken: string; tokenType: string; expiresAtUtc: string }
export interface Task { id: number; title: string; description: string; isCompleted: boolean; createdAtUtc: string; updatedAtUtc: string }
export interface TaskInput { title: string; description: string; isCompleted: boolean }
export interface TaskPage { items: Task[]; total: number; page: number; pageSize: number }
export interface Department { id: number; parentId: number | null; name: string; sortOrder: number; isEnabled: boolean }
export type DepartmentInput = Omit<Department, 'id'>
export interface SystemUser { id: number; userName: string; displayName: string; departmentId: number | null; departmentName: string; isEnabled: boolean; createdAtUtc: string; roleNames: string; roleIds: number[] }
export interface SystemRole { id: number; name: string; code: string; description: string; isEnabled: boolean; permissionIds: number[]; menuIds: number[] }
export interface SystemPermission { id: number; code: string; name: string }
export interface SystemMenu { id: number; parentId: number | null; name: string; path: string; icon: string; permissionCode: string; sortOrder: number; isEnabled: boolean }
export interface DictionaryItem { id: number; typeId: number; label: string; value: string; sortOrder: number; isEnabled: boolean }
export interface DictionaryType { id: number; name: string; code: string; isEnabled: boolean; items: DictionaryItem[] }
export interface LeaveApplication { id: number; userId: number; applicantName: string; startAtUtc: string; endAtUtc: string; reason: string; status: 'Pending' | 'Approved' | 'Rejected' | 'Cancelled'; reviewNote: string; reviewerName?: string | null; reviewedAtUtc?: string | null; createdAtUtc: string }
export interface LeaveApplicationInput { startAt: string; endAt: string; reason: string }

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

export const departmentApi = {
  list: (token: string) => request<Department[]>('/api/departments', {}, token),
  create: (token: string, data: DepartmentInput) => request<Department>('/api/departments', { method: 'POST', body: JSON.stringify(data) }, token),
  update: (token: string, id: number, data: DepartmentInput) => request<Department>(`/api/departments/${id}`, { method: 'PUT', body: JSON.stringify(data) }, token),
  delete: (token: string, id: number) => request<void>(`/api/departments/${id}`, { method: 'DELETE' }, token),
}

export const systemApi = {
  users: (token: string) => request<SystemUser[]>('/api/users', {}, token),
  saveUser: (token: string, data: object, id?: number) => request<SystemUser>(id ? `/api/users/${id}` : '/api/users', { method: id ? 'PUT' : 'POST', body: JSON.stringify(data) }, token),
  deleteUser: (token: string, id: number) => request<void>(`/api/users/${id}`, { method: 'DELETE' }, token),
  roles: (token: string) => request<SystemRole[]>('/api/roles', {}, token),
  assignableRoles: (token: string) => request<SystemRole[]>('/api/roles/assignable', {}, token),
  permissions: (token: string) => request<SystemPermission[]>('/api/roles/permissions', {}, token),
  saveRole: (token: string, data: object, id?: number) => request<SystemRole>(id ? `/api/roles/${id}` : '/api/roles', { method: id ? 'PUT' : 'POST', body: JSON.stringify(data) }, token),
  deleteRole: (token: string, id: number) => request<void>(`/api/roles/${id}`, { method: 'DELETE' }, token),
  menus: (token: string) => request<SystemMenu[]>('/api/menus', {}, token),
  saveMenu: (token: string, data: object, id?: number) => request<SystemMenu>(id ? `/api/menus/${id}` : '/api/menus', { method: id ? 'PUT' : 'POST', body: JSON.stringify(data) }, token),
  deleteMenu: (token: string, id: number) => request<void>(`/api/menus/${id}`, { method: 'DELETE' }, token),
  dictionaries: (token: string) => request<DictionaryType[]>('/api/dictionaries', {}, token),
  saveDictionaryType: (token: string, data: object, id?: number) => request<DictionaryType>(id ? `/api/dictionaries/types/${id}` : '/api/dictionaries/types', { method: id ? 'PUT' : 'POST', body: JSON.stringify(data) }, token),
  deleteDictionaryType: (token: string, id: number) => request<void>(`/api/dictionaries/types/${id}`, { method: 'DELETE' }, token),
  saveDictionaryItem: (token: string, typeId: number, data: object, id?: number) => request<DictionaryItem>(id ? `/api/dictionaries/items/${id}` : `/api/dictionaries/types/${typeId}/items`, { method: id ? 'PUT' : 'POST', body: JSON.stringify(data) }, token),
  deleteDictionaryItem: (token: string, id: number) => request<void>(`/api/dictionaries/items/${id}`, { method: 'DELETE' }, token),
}

export const leaveApi = {
  list: (token: string) => request<LeaveApplication[]>('/api/leaves', {}, token),
  create: (token: string, data: LeaveApplicationInput) => request<{ id: number; status: string }>('/api/leaves', { method: 'POST', body: JSON.stringify(data) }, token),
  update: (token: string, id: number, data: LeaveApplicationInput) => request<void>(`/api/leaves/${id}`, { method: 'PUT', body: JSON.stringify(data) }, token),
  cancel: (token: string, id: number) => request<void>(`/api/leaves/${id}`, { method: 'DELETE' }, token),
  approve: (token: string, id: number) => request<void>(`/api/leaves/${id}/approve`, { method: 'POST', body: JSON.stringify({}) }, token),
  reject: (token: string, id: number, note: string) => request<void>(`/api/leaves/${id}/reject`, { method: 'POST', body: JSON.stringify({ note }) }, token),
}