export class ApiRequestError extends Error {
  constructor(
    public readonly kind: 'network' | 'http' | 'invalid-response',
    message: string,
    public readonly originalError?: unknown,
    public readonly status?: number
  ) {
    super(message)
    this.name = 'ApiRequestError'
  }
}

export class ApiClient {
  private static baseUrl: string = import.meta.env.VITE_API_BASE_URL

  static async get<S>(url: string, query?: Record<string, string | number | boolean | null | undefined>): Promise<S> {
    const params = new URLSearchParams()
    for (const [key, value] of Object.entries(query ?? {})) {
      if (value !== null && value !== undefined) params.append(key, String(value))
    }
    const queryString = params.toString()
    return this.requestJson<S>(url + (queryString ? `${url.includes('?') ? '&' : '?'}${queryString}` : ''), { method: 'GET' })
  }

  static async postForm<S>(url: string, body: FormData): Promise<S> {
    return this.requestJson<S>(url, { method: 'POST', body })
  }

  static async postJson<S>(url: string, body: unknown): Promise<S> {
    return this.requestJson<S>(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body)
    })
  }

  static async put<S>(url: string, body: unknown): Promise<S> {
    return this.requestJson<S>(url, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body)
    })
  }

  static async delete(url: string): Promise<void> {
    await this.request(url, { method: 'DELETE' })
  }

  private static async requestJson<S>(url: string, init: RequestInit): Promise<S> {
    const response = await this.request(url, init)
    try {
      return await response.json() as S
    } catch (error) {
      throw new ApiRequestError('invalid-response', 'The server returned an invalid response.', error, response.status)
    }
  }

  private static async request(url: string, init: RequestInit): Promise<Response> {
    const headers = new Headers(init.headers)
    const token = localStorage.getItem('token')
    if (token) headers.set('Authorization', `Bearer ${token}`)

    let response: Response
    try {
      response = await fetch(this.baseUrl + url, { ...init, headers })
    } catch (error) {
      throw new ApiRequestError('network', 'Could not reach the server.', error)
    }

    if (!response.ok) {
      let message = `Request failed (HTTP ${response.status}).`
      let text: string
      try {
        text = await response.text()
      } catch (error) {
        throw new ApiRequestError('invalid-response', 'Could not read the server response.', error, response.status)
      }
      if (text) {
        try {
          const error: unknown = JSON.parse(text)
          if (typeof error === 'object' && error !== null && 'errors' in error &&
              Array.isArray(error.errors) && error.errors.every((entry: unknown) => typeof entry === 'string') &&
              error.errors.length > 0) {
            message = error.errors.join('\n')
          } else if (typeof error === 'object' && error !== null && 'title' in error &&
                     typeof error.title === 'string') {
            message = error.title
          }
        } catch {
          message = `Request failed (HTTP ${response.status}).`
        }
      }
      throw new ApiRequestError('http', message, undefined, response.status)
    }

    return response
  }
}
