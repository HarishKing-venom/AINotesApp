"use client";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { useAuth } from "@/lib/auth-context";
import { KeyRound, ShieldCheck } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";

export default function LoginPage() {
  const { login } = useAuth();
  const router = useRouter();
  const [token, setToken] = useState("");
  const [error, setError] = useState("");

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const trimmed = token.trim();
    if (!trimmed) {
      setError("Paste a valid Azure AD Bearer token.");
      return;
    }
    login(trimmed);
    router.push("/notes");
  }

  return (
    <div className="flex min-h-[70vh] items-center justify-center">
      <Card className="w-full max-w-md">
        <CardHeader className="text-center">
          <div className="mx-auto mb-3 flex h-12 w-12 items-center justify-center rounded-full bg-blue-50">
            <KeyRound className="h-6 w-6 text-blue-600" />
          </div>
          <CardTitle>Configure Access Token</CardTitle>
          <CardDescription>
            Paste your Azure AD Bearer token to authenticate with the AzureNotesAPI.
            Obtain one via the Swagger UI or{" "}
            <code className="rounded bg-gray-100 px-1 text-xs">az account get-access-token</code>.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSubmit} className="space-y-4">
            <div className="space-y-1.5">
              <label className="text-sm font-medium text-gray-700" htmlFor="token">
                Bearer Token
              </label>
              <Input
                id="token"
                type="password"
                placeholder="eyJ0eXAiOiJKV1QiLCJhbGci..."
                value={token}
                onChange={(e) => { setToken(e.target.value); setError(""); }}
                className="font-mono text-xs"
              />
              {error && <p className="text-xs text-red-600">{error}</p>}
            </div>

            <Button type="submit" className="w-full gap-2">
              <ShieldCheck className="h-4 w-4" />
              Save &amp; Continue
            </Button>
          </form>

          <div className="mt-6 rounded-md bg-amber-50 border border-amber-200 p-3 text-xs text-amber-800">
            <strong>Local development:</strong> Run{" "}
            <code className="rounded bg-amber-100 px-1">az account get-access-token --resource api://AzureNotesAPI --query accessToken -o tsv</code>{" "}
            to get a token. Tokens are stored in <code className="rounded bg-amber-100 px-1">sessionStorage</code> only.
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
