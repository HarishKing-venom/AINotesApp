export interface NoteResponse {
  id: string;
  title: string;
  content: string;
  aiSummary: string | null;
  aiTags: string[];
  ownerId: string;
  createdAt: string;
  updatedAt: string;
  attachmentCount: number;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface AttachmentResponse {
  id: string;
  noteId: string;
  blobName: string;
  originalFileName: string;
  contentType: string;
  sizeBytes: number;
  extractedText: string | null;
  blobSummary: string | null;
  uploadedAt: string;
  uploadedBy: string;
}

export interface AttachmentDownloadResponse {
  attachmentId: string;
  originalFileName: string;
  sasUrl: string;
  expiresAt: string;
}

export interface AskQuestionResponse {
  noteId: string;
  question: string;
  answer: string;
}

export interface NoteTagsResponse {
  noteId: string;
  tags: string[];
}

export interface AdminStatsResponse {
  totalNoteCount: number;
  totalAttachmentCount: number;
  totalStorageBytes: number;
  totalAISummarizationCalls: number;
}

export interface CreateNoteRequest {
  title: string;
  content: string;
}

export interface UpdateNoteRequest {
  title: string;
  content: string;
}

export interface ApiError {
  title: string;
  detail: string;
  status: number;
}
