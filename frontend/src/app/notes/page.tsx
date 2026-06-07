"use client";

import { CreateNoteDialog } from "@/components/notes/create-note-dialog";
import { NoteCard } from "@/components/notes/note-card";
import { Button } from "@/components/ui/button";
import { useToast } from "@/components/ui/toast";
import { notesApi } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import type { NoteResponse, PagedResult } from "@/types";
import { BookOpen, ChevronLeft, ChevronRight, Loader2, Lock } from "lucide-react";
import Link from "next/link";
import { useCallback, useEffect, useState } from "react";

const PAGE_SIZE = 12;

export default function NotesPage() {
  const { isAuthenticated } = useAuth();
  const { toast } = useToast();
  const [result, setResult] = useState<PagedResult<NoteResponse> | null>(null);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(false);

  const load = useCallback(async (p: number) => {
    setLoading(true);
    try {
      const data = await notesApi.list(p, PAGE_SIZE);
      setResult(data);
      setPage(p);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load notes.", "error");
    } finally {
      setLoading(false);
    }
  }, [toast]);

  useEffect(() => {
    if (isAuthenticated) load(1);
  }, [isAuthenticated, load]);

  async function handleDelete(id: string) {
    if (!confirm("Soft-delete this note?")) return;
    try {
      await notesApi.delete(id);
      toast("Note deleted.", "success");
      load(page);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Delete failed.", "error");
    }
  }

  function handleCreated(note: NoteResponse) {
    toast(`"${note.title}" created.`, "success");
    load(1);
  }

  if (!isAuthenticated) {
    return (
      <div className="flex flex-col items-center justify-center gap-4 py-24 text-center">
        <Lock className="h-10 w-10 text-gray-300" />
        <p className="text-gray-500">You need to configure your access token first.</p>
        <Link href="/login">
          <Button>Configure token</Button>
        </Link>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold text-gray-900">My Notes</h1>
          {result && (
            <p className="text-sm text-gray-500 mt-0.5">
              {result.totalCount} note{result.totalCount !== 1 ? "s" : ""}
            </p>
          )}
        </div>
        <CreateNoteDialog onCreated={handleCreated} />
      </div>

      {/* Content */}
      {loading ? (
        <div className="flex justify-center py-20">
          <Loader2 className="h-8 w-8 animate-spin text-blue-600" />
        </div>
      ) : result?.items.length === 0 ? (
        <div className="flex flex-col items-center justify-center gap-3 py-24 text-center">
          <BookOpen className="h-10 w-10 text-gray-300" />
          <p className="text-gray-500">No notes yet. Create your first one!</p>
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {result?.items.map((note) => (
            <NoteCard key={note.id} note={note} onDelete={handleDelete} />
          ))}
        </div>
      )}

      {/* Pagination */}
      {result && result.totalPages > 1 && (
        <div className="flex items-center justify-center gap-3 pt-2">
          <Button
            variant="outline"
            size="sm"
            onClick={() => load(page - 1)}
            disabled={!result.hasPreviousPage || loading}
          >
            <ChevronLeft className="h-4 w-4" />
            Previous
          </Button>
          <span className="text-sm text-gray-600">
            Page {result.page} of {result.totalPages}
          </span>
          <Button
            variant="outline"
            size="sm"
            onClick={() => load(page + 1)}
            disabled={!result.hasNextPage || loading}
          >
            Next
            <ChevronRight className="h-4 w-4" />
          </Button>
        </div>
      )}
    </div>
  );
}
