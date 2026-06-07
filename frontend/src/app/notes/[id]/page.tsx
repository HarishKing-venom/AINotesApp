"use client";

import { AskDialog } from "@/components/notes/ask-dialog";
import { EditNoteDialog } from "@/components/notes/edit-note-dialog";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useToast } from "@/components/ui/toast";
import { notesApi } from "@/lib/api";
import { formatDate } from "@/lib/utils";
import type { NoteResponse } from "@/types";
import {
  ArrowLeft,
  Loader2,
  RefreshCw,
  Sparkles,
  Tag,
  Trash2,
  Zap,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { AttachmentsPanel } from "@/components/attachments/attachments-panel";

export default function NoteDetailPage({ params }: { params: { id: string } }) {
  const router = useRouter();
  const { toast } = useToast();
  const [note, setNote] = useState<NoteResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [summarizing, setSummarizing] = useState(false);
  const [tagsLoading, setTagsLoading] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const data = await notesApi.get(params.id);
      setNote(data);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load note.", "error");
    } finally {
      setLoading(false);
    }
  }, [params.id, toast]);

  useEffect(() => { load(); }, [load]);

  async function handleDelete() {
    if (!confirm("Soft-delete this note?")) return;
    try {
      await notesApi.delete(params.id);
      toast("Note deleted.", "success");
      router.push("/notes");
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Delete failed.", "error");
    }
  }

  async function handleSummarize(async: boolean) {
    setSummarizing(true);
    try {
      const result = await notesApi.summarize(params.id, async);
      if (async) {
        toast("Summarization enqueued — check back shortly.", "info");
      } else {
        setNote(result as NoteResponse);
        toast("Summary generated.", "success");
      }
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Summarization failed.", "error");
    } finally {
      setSummarizing(false);
    }
  }

  async function handleRefreshTags() {
    if (!note) return;
    setTagsLoading(true);
    try {
      const res = await notesApi.tags(params.id);
      setNote({ ...note, aiTags: res.tags });
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load tags.", "error");
    } finally {
      setTagsLoading(false);
    }
  }

  if (loading) {
    return (
      <div className="flex justify-center py-24">
        <Loader2 className="h-8 w-8 animate-spin text-blue-600" />
      </div>
    );
  }

  if (!note) return null;

  return (
    <div className="space-y-6 max-w-4xl mx-auto">
      {/* Back + actions */}
      <div className="flex flex-wrap items-center gap-2">
        <Link href="/notes">
          <Button variant="ghost" size="sm" className="gap-1.5">
            <ArrowLeft className="h-4 w-4" /> Notes
          </Button>
        </Link>
        <div className="ml-auto flex flex-wrap gap-2">
          <EditNoteDialog note={note} onUpdated={setNote} />
          <AskDialog noteId={note.id} />
          <Button
            variant="outline"
            size="sm"
            className="gap-1.5"
            onClick={() => handleSummarize(false)}
            disabled={summarizing}
          >
            {summarizing ? <Loader2 className="h-4 w-4 animate-spin" /> : <Sparkles className="h-4 w-4" />}
            Summarize
          </Button>
          <Button
            variant="outline"
            size="sm"
            className="gap-1.5"
            onClick={() => handleSummarize(true)}
            disabled={summarizing}
          >
            <Zap className="h-4 w-4" /> Async Summarize
          </Button>
          <Button
            variant="destructive"
            size="sm"
            className="gap-1.5"
            onClick={handleDelete}
          >
            <Trash2 className="h-4 w-4" /> Delete
          </Button>
        </div>
      </div>

      {/* Note content */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-2xl">{note.title}</CardTitle>
          <p className="text-xs text-gray-400">
            Created {formatDate(note.createdAt)} · Updated {formatDate(note.updatedAt)}
          </p>
        </CardHeader>
        <CardContent>
          <p className="whitespace-pre-wrap text-gray-700 leading-relaxed">{note.content}</p>
        </CardContent>
      </Card>

      {/* AI Summary */}
      {note.aiSummary && (
        <Card className="border-blue-100 bg-blue-50">
          <CardHeader className="pb-2">
            <CardTitle className="text-sm font-semibold text-blue-700 flex items-center gap-1.5">
              <Sparkles className="h-4 w-4" /> AI Summary
            </CardTitle>
          </CardHeader>
          <CardContent>
            <p className="text-sm text-blue-900">{note.aiSummary}</p>
          </CardContent>
        </Card>
      )}

      {/* AI Tags */}
      <Card>
        <CardHeader className="pb-2">
          <div className="flex items-center justify-between">
            <CardTitle className="text-sm font-semibold text-gray-700 flex items-center gap-1.5">
              <Tag className="h-4 w-4" /> AI Tags
            </CardTitle>
            <Button
              variant="ghost"
              size="sm"
              onClick={handleRefreshTags}
              disabled={tagsLoading}
              className="h-7 gap-1 text-xs"
            >
              {tagsLoading ? <Loader2 className="h-3 w-3 animate-spin" /> : <RefreshCw className="h-3 w-3" />}
              Refresh
            </Button>
          </div>
        </CardHeader>
        <CardContent>
          {note.aiTags.length > 0 ? (
            <div className="flex flex-wrap gap-1.5">
              {note.aiTags.map((tag) => (
                <Badge key={tag} variant="secondary" className="gap-1">
                  <Tag className="h-2.5 w-2.5" /> {tag}
                </Badge>
              ))}
            </div>
          ) : (
            <p className="text-sm text-gray-400">
              No tags yet. Run &quot;Summarize&quot; to generate tags.
            </p>
          )}
        </CardContent>
      </Card>

      {/* Attachments */}
      <AttachmentsPanel noteId={note.id} />
    </div>
  );
}
