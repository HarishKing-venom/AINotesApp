import type {
  AdminStatsResponse,
  AskQuestionResponse,
  AttachmentDownloadResponse,
  AttachmentResponse,
  CreateNoteRequest,
  NoteResponse,
  NoteTagsResponse,
  PagedResult,
  UpdateNoteRequest,
} from "@/types";

const BASE_URL = process.env.NEXT_PUBLIC_API_BASE_URL ?? "https://localhost:5001";

// Token is stored in sessionStorage so it survives page navigation but not tab close.
export function getToken(): string | null {
  if (typeof window === "undefined") return null;
  return sessionStorage.getItem("azure_notes_token");
}

export function setToken(token: string) {
  sessionStorage.setItem("azure_notes_token", token);
}

export function clearToken() {
  sessionStorage.removeItem("azure_notes_token");
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = getToken();
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...(init.headers as Record<string, string>),
  };
  if (token) headers["Authorization"] = `Bearer ${token}`;

  const res = await fetch(`${BASE_URL}${path}`, { ...init, headers });

  if (!res.ok) {
    let detail = res.statusText;
    try {
      const body = await res.json();
      detail = body.detail ?? body.title ?? detail;
    } catch {
      // ignore parse errors
    }
    throw new Error(detail);
  }

  // 204 No Content
  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

// ── Notes ────────────────────────────────────────────────────────────────────

export const notesApi = {
  list: (page = 1, pageSize = 20) =>
    request<PagedResult<NoteResponse>>(`/api/notes?page=${page}&pageSize=${pageSize}`),

  get: (id: string) =>
    request<NoteResponse>(`/api/notes/${id}`),

  create: (data: CreateNoteRequest) =>
    request<NoteResponse>("/api/notes", {
      method: "POST",
      body: JSON.stringify(data),
    }),

  update: (id: string, data: UpdateNoteRequest) =>
    request<NoteResponse>(`/api/notes/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  delete: (id: string) =>
    request<void>(`/api/notes/${id}`, { method: "DELETE" }),

  summarize: (id: string, async = false) =>
    request<NoteResponse | { message: string; noteId: string }>(
      `/api/notes/${id}/summarize?async=${async}`,
      { method: "POST" }
    ),

  ask: (id: string, question: string) =>
    request<AskQuestionResponse>(`/api/notes/${id}/ask`, {
      method: "POST",
      body: JSON.stringify({ question }),
    }),

  tags: (id: string) =>
    request<NoteTagsResponse>(`/api/notes/${id}/tags`),
};

// ── Attachments ───────────────────────────────────────────────────────────────

export const attachmentsApi = {
  list: (noteId: string) =>
    request<AttachmentResponse[]>(`/api/notes/${noteId}/attachments`),

  upload: async (noteId: string, file: File): Promise<AttachmentResponse> => {
    const token = getToken();
    const formData = new FormData();
    formData.append("file", file);

    const headers: Record<string, string> = {};
    if (token) headers["Authorization"] = `Bearer ${token}`;

    const res = await fetch(`${BASE_URL}/api/notes/${noteId}/attachments`, {
      method: "POST",
      headers,
      body: formData,
    });

    if (!res.ok) {
      let detail = res.statusText;
      try {
        const body = await res.json();
        detail = body.detail ?? body.title ?? detail;
      } catch { /* ignore */ }
      throw new Error(detail);
    }
    return res.json();
  },

  downloadUrl: (noteId: string, attachmentId: string) =>
    request<AttachmentDownloadResponse>(
      `/api/notes/${noteId}/attachments/${attachmentId}/download`
    ),

  delete: (noteId: string, attachmentId: string) =>
    request<void>(`/api/notes/${noteId}/attachments/${attachmentId}`, {
      method: "DELETE",
    }),
};

// ── Admin ─────────────────────────────────────────────────────────────────────

export const adminApi = {
  notes: (page = 1, pageSize = 20) =>
    request<PagedResult<NoteResponse>>(
      `/api/admin/notes?page=${page}&pageSize=${pageSize}`
    ),

  stats: () => request<AdminStatsResponse>("/api/admin/stats"),
};
