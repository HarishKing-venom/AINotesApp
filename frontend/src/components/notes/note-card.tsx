"use client";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { formatDate } from "@/lib/utils";
import type { NoteResponse } from "@/types";
import { FileText, Paperclip, Tag, Trash2 } from "lucide-react";
import Link from "next/link";

interface NoteCardProps {
  note: NoteResponse;
  onDelete: (id: string) => void;
}

export function NoteCard({ note, onDelete }: NoteCardProps) {
  return (
    <Card className="flex flex-col hover:shadow-md transition-shadow">
      <CardHeader className="pb-2">
        <div className="flex items-start justify-between gap-2">
          <CardTitle className="line-clamp-1 text-base">
            <Link href={`/notes/${note.id}`} className="hover:text-blue-600 transition-colors">
              {note.title}
            </Link>
          </CardTitle>
          <Button
            variant="ghost"
            size="icon"
            className="h-7 w-7 shrink-0 text-gray-400 hover:text-red-600"
            onClick={() => onDelete(note.id)}
          >
            <Trash2 className="h-4 w-4" />
          </Button>
        </div>
        <p className="text-xs text-gray-400">{formatDate(note.updatedAt)}</p>
      </CardHeader>

      <CardContent className="flex-1 pb-3">
        <p className="line-clamp-3 text-sm text-gray-600">{note.content}</p>
        {note.aiSummary && (
          <div className="mt-3 rounded-md bg-blue-50 border border-blue-100 p-2">
            <p className="text-xs font-medium text-blue-700 mb-0.5 flex items-center gap-1">
              <FileText className="h-3 w-3" /> AI Summary
            </p>
            <p className="text-xs text-blue-800 line-clamp-2">{note.aiSummary}</p>
          </div>
        )}
        {note.aiTags.length > 0 && (
          <div className="mt-2 flex flex-wrap gap-1">
            {note.aiTags.map((tag) => (
              <Badge key={tag} variant="secondary" className="gap-0.5">
                <Tag className="h-2.5 w-2.5" />
                {tag}
              </Badge>
            ))}
          </div>
        )}
      </CardContent>

      <CardFooter className="pt-0 gap-3 text-xs text-gray-400">
        {note.attachmentCount > 0 && (
          <span className="flex items-center gap-1">
            <Paperclip className="h-3 w-3" />
            {note.attachmentCount} attachment{note.attachmentCount !== 1 ? "s" : ""}
          </span>
        )}
        <Link
          href={`/notes/${note.id}`}
          className="ml-auto text-blue-600 hover:underline font-medium"
        >
          Open →
        </Link>
      </CardFooter>
    </Card>
  );
}
