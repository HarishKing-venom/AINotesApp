"use client";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useToast } from "@/components/ui/toast";
import { adminApi } from "@/lib/api";
import { formatBytes, formatDate } from "@/lib/utils";
import type { AdminStatsResponse, NoteResponse, PagedResult } from "@/types";
import {
  BarChart3,
  Brain,
  ChevronLeft,
  ChevronRight,
  FileText,
  HardDrive,
  Loader2,
  Tag,
} from "lucide-react";
import Link from "next/link";
import { useCallback, useEffect, useState } from "react";

const PAGE_SIZE = 15;

function StatCard({
  icon: Icon,
  label,
  value,
  color,
}: {
  icon: React.ElementType;
  label: string;
  value: string | number;
  color: string;
}) {
  return (
    <Card>
      <CardContent className="flex items-center gap-4 p-5">
        <div className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${color}`}>
          <Icon className="h-5 w-5 text-white" />
        </div>
        <div>
          <p className="text-2xl font-bold text-gray-900">{value}</p>
          <p className="text-sm text-gray-500">{label}</p>
        </div>
      </CardContent>
    </Card>
  );
}

export default function AdminPage() {
  const { toast } = useToast();
  const [stats, setStats] = useState<AdminStatsResponse | null>(null);
  const [result, setResult] = useState<PagedResult<NoteResponse> | null>(null);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);

  const loadNotes = useCallback(async (p: number) => {
    try {
      const data = await adminApi.notes(p, PAGE_SIZE);
      setResult(data);
      setPage(p);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load notes.", "error");
    }
  }, [toast]);

  const loadStats = useCallback(async () => {
    try {
      const data = await adminApi.stats();
      setStats(data);
    } catch (err: unknown) {
      toast(err instanceof Error ? err.message : "Failed to load stats.", "error");
    }
  }, [toast]);

  useEffect(() => {
    setLoading(true);
    Promise.all([loadStats(), loadNotes(1)]).finally(() => setLoading(false));
  }, [loadStats, loadNotes]);

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-3">
        <BarChart3 className="h-6 w-6 text-blue-600" />
        <h1 className="text-2xl font-bold text-gray-900">Admin Dashboard</h1>
      </div>

      {/* Stats */}
      {stats && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <StatCard icon={FileText} label="Total Notes" value={stats.totalNoteCount} color="bg-blue-500" />
          <StatCard icon={FileText} label="Attachments" value={stats.totalAttachmentCount} color="bg-purple-500" />
          <StatCard icon={HardDrive} label="Storage Used" value={formatBytes(stats.totalStorageBytes)} color="bg-green-500" />
          <StatCard icon={Brain} label="AI Summarizations" value={stats.totalAISummarizationCalls} color="bg-orange-500" />
        </div>
      )}

      {/* All Notes Table */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-base">All Notes</CardTitle>
          {result && (
            <p className="text-sm text-gray-500">{result.totalCount} total</p>
          )}
        </CardHeader>
        <CardContent className="p-0">
          {loading ? (
            <div className="flex justify-center py-12">
              <Loader2 className="h-6 w-6 animate-spin text-blue-600" />
            </div>
          ) : (
            <>
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-gray-100 bg-gray-50 text-left text-xs font-medium text-gray-500 uppercase tracking-wide">
                      <th className="px-4 py-3">Title</th>
                      <th className="px-4 py-3">Owner</th>
                      <th className="px-4 py-3">Tags</th>
                      <th className="px-4 py-3">Attachments</th>
                      <th className="px-4 py-3">Updated</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-gray-50">
                    {result?.items.map((note) => (
                      <tr key={note.id} className="hover:bg-gray-50 transition-colors">
                        <td className="px-4 py-3 max-w-xs">
                          <Link
                            href={`/notes/${note.id}`}
                            className="font-medium text-blue-600 hover:underline truncate block"
                          >
                            {note.title}
                          </Link>
                          {note.aiSummary && (
                            <p className="text-xs text-gray-400 truncate mt-0.5">{note.aiSummary}</p>
                          )}
                        </td>
                        <td className="px-4 py-3">
                          <code className="rounded bg-gray-100 px-1.5 py-0.5 text-xs text-gray-600">
                            {note.ownerId.slice(0, 8)}…
                          </code>
                        </td>
                        <td className="px-4 py-3">
                          <div className="flex flex-wrap gap-1">
                            {note.aiTags.slice(0, 3).map((tag) => (
                              <Badge key={tag} variant="secondary" className="gap-0.5 text-xs">
                                <Tag className="h-2.5 w-2.5" />{tag}
                              </Badge>
                            ))}
                          </div>
                        </td>
                        <td className="px-4 py-3 text-gray-600">{note.attachmentCount}</td>
                        <td className="px-4 py-3 text-gray-400 whitespace-nowrap text-xs">
                          {formatDate(note.updatedAt)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              {/* Pagination */}
              {result && result.totalPages > 1 && (
                <div className="flex items-center justify-center gap-3 border-t border-gray-100 px-4 py-3">
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => loadNotes(page - 1)}
                    disabled={!result.hasPreviousPage}
                  >
                    <ChevronLeft className="h-4 w-4" /> Previous
                  </Button>
                  <span className="text-sm text-gray-600">
                    Page {result.page} of {result.totalPages}
                  </span>
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => loadNotes(page + 1)}
                    disabled={!result.hasNextPage}
                  >
                    Next <ChevronRight className="h-4 w-4" />
                  </Button>
                </div>
              )}
            </>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
