"use client";

import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle, DialogTrigger } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { notesApi } from "@/lib/api";
import { Loader2, MessageCircle } from "lucide-react";
import { useState } from "react";

interface AskDialogProps {
  noteId: string;
}

export function AskDialog({ noteId }: AskDialogProps) {
  const [open, setOpen] = useState(false);
  const [question, setQuestion] = useState("");
  const [answer, setAnswer] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  async function handleAsk(e: React.FormEvent) {
    e.preventDefault();
    if (!question.trim()) { setError("Enter a question."); return; }
    setLoading(true); setError(""); setAnswer("");
    try {
      const res = await notesApi.ask(noteId, question.trim());
      setAnswer(res.answer);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : "Failed to get answer.");
    } finally {
      setLoading(false);
    }
  }

  function handleOpenChange(v: boolean) {
    setOpen(v);
    if (!v) { setQuestion(""); setAnswer(""); setError(""); }
  }

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogTrigger asChild>
        <Button variant="outline" size="sm" className="gap-1.5">
          <MessageCircle className="h-4 w-4" /> Ask AI
        </Button>
      </DialogTrigger>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader><DialogTitle>Ask a Question</DialogTitle></DialogHeader>
        <form onSubmit={handleAsk} className="space-y-4">
          <div className="space-y-1.5">
            <label className="text-sm font-medium text-gray-700">Your question</label>
            <Input
              placeholder="What is the main topic of this note?"
              value={question}
              onChange={(e) => { setQuestion(e.target.value); setError(""); }}
            />
            {error && <p className="text-xs text-red-600">{error}</p>}
          </div>

          {answer && (
            <div className="rounded-md bg-blue-50 border border-blue-100 p-3">
              <p className="text-xs font-semibold text-blue-700 mb-1">AI Answer</p>
              <p className="text-sm text-blue-900 whitespace-pre-wrap">{answer}</p>
            </div>
          )}

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setOpen(false)}>Close</Button>
            <Button type="submit" disabled={loading}>
              {loading && <Loader2 className="h-4 w-4 animate-spin" />} Ask
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
