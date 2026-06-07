"use client";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useToast } from "@/components/ui/toast";
import { attachmentsApi } from "@/lib/api";
import { formatBytes, formatDate } from "@/lib/utils";
import type { AttachmentResponse } from "@/types";
import {
  Download,
  FileText,
  Image,
  Loader2,
  Paperclip,
  Trash2,
  Upload,
} from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";

const ALLOWED_TYPES = [
  "application/pdf",
  "text/plain",
  "text/markdown",
  "image/png",
  "image/jpeg",
  "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
];

function FileIcon({ contentType }: { contentType: string }) {
  if (contentType.startsWith("image/"))
    return <Image className="h-4 w-4 text-purple-500" aria-hidden="true" />;
  return <FileText className="h-4 w-4 text-blue-500" aria-hidden="true" />;
}

interface AttachmentsPanelProps {
  noteId: string;
}

export function AttachmentsPanel({ noteId }: AttachmentsPanelProps) {
  const { toast } = useToast();
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [attachments, setAttachments] = useState<AttachmentResponse[]>([]);
  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [downloadingId, setDownloadingId] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const data = await attachmentsApi.list(noteId);
      setAttachments(data);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load attachments.", "error");
    } finally {
      setLoading(false);
    }
  }, [noteId, toast]);

  useEffect(() => { load(); }, [load]);

  async function handleUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    if (!ALLOWED_TYPES.includes(file.type)) {
      toast(`File type "${file.type}" is not allowed.`, "error");
      return;
    }
    if (file.size > 10 * 1024 * 1024) {
      toast("File exceeds the 10 MB limit.", "error");
      return;
    }

    setUploading(true);
    try {
      const attachment = await attachmentsApi.upload(noteId, file);
      setAttachments((prev) => [attachment, ...prev]);
      toast(`"${file.name}" uploaded.`, "success");
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Upload failed.", "error");
    } finally {
      setUploading(false);
      if (fileInputRef.current) fileInputRef.current.value = "";
    }
  }

  async function handleDownload(attachment: AttachmentResponse) {
    setDownloadingId(attachment.id);
    try {
      const res = await attachmentsApi.downloadUrl(noteId, attachment.id);
      window.open(res.sasUrl, "_blank", "noopener,noreferrer");
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to get download URL.", "error");
    } finally {
      setDownloadingId(null);
    }
  }

  async function handleDelete(attachment: AttachmentResponse) {
    if (!confirm(`Delete "${attachment.originalFileName}"?`)) return;
    setDeletingId(attachment.id);
    try {
      await attachmentsApi.delete(noteId, attachment.id);
      setAttachments((prev) => prev.filter((a) => a.id !== attachment.id));
      toast("Attachment deleted.", "success");
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Delete failed.", "error");
    } finally {
      setDeletingId(null);
    }
  }

  return (
    <Card>
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <CardTitle className="text-sm font-semibold text-gray-700 flex items-center gap-1.5">
            <Paperclip className="h-4 w-4" />
            Attachments
            {attachments.length > 0 && (
              <Badge variant="secondary" className="ml-1">{attachments.length}</Badge>
            )}
          </CardTitle>
          <div>
            <input
              ref={fileInputRef}
              type="file"
              className="hidden"
              accept=".pdf,.txt,.md,.png,.jpg,.jpeg,.docx"
              onChange={handleUpload}
            />
            <Button
              variant="outline"
              size="sm"
              className="gap-1.5"
              onClick={() => fileInputRef.current?.click()}
              disabled={uploading}
            >
              {uploading ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                <Upload className="h-4 w-4" />
              )}
              Upload
            </Button>
          </div>
        </div>
        <p className="text-xs text-gray-400">
          PDF, TXT, MD, PNG, JPEG, DOCX · max 10 MB
        </p>
      </CardHeader>

      <CardContent>
        {loading ? (
          <div className="flex justify-center py-6">
            <Loader2 className="h-5 w-5 animate-spin text-blue-600" />
          </div>
        ) : attachments.length === 0 ? (
          <p className="text-center text-sm text-gray-400 py-6">
            No attachments yet.
          </p>
        ) : (
          <ul className="divide-y divide-gray-100">
            {attachments.map((a) => (
              <li key={a.id} className="flex items-start gap-3 py-3">
                <div className="mt-0.5 shrink-0">
                  <FileIcon contentType={a.contentType} />
                </div>
                <div className="flex-1 min-w-0">
                  <p className="truncate text-sm font-medium text-gray-800">
                    {a.originalFileName}
                  </p>
                  <p className="text-xs text-gray-400">
                    {formatBytes(a.sizeBytes)} · {formatDate(a.uploadedAt)}
                  </p>
                  {a.blobSummary && (
                    <p className="mt-1 text-xs text-blue-700 bg-blue-50 rounded px-2 py-1 line-clamp-2">
                      {a.blobSummary}
                    </p>
                  )}
                </div>
                <div className="flex shrink-0 gap-1">
                  <Button
                    variant="ghost"
                    size="icon"
                    className="h-7 w-7 text-gray-400 hover:text-blue-600"
                    onClick={() => handleDownload(a)}
                    disabled={downloadingId === a.id}
                    title="Download"
                  >
                    {downloadingId === a.id ? (
                      <Loader2 className="h-4 w-4 animate-spin" />
                    ) : (
                      <Download className="h-4 w-4" />
                    )}
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon"
                    className="h-7 w-7 text-gray-400 hover:text-red-600"
                    onClick={() => handleDelete(a)}
                    disabled={deletingId === a.id}
                    title="Delete"
                  >
                    {deletingId === a.id ? (
                      <Loader2 className="h-4 w-4 animate-spin" />
                    ) : (
                      <Trash2 className="h-4 w-4" />
                    )}
                  </Button>
                </div>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  );
}
