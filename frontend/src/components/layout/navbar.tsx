"use client";

import { useAuth } from "@/lib/auth-context";
import { BookOpen, LayoutDashboard, LogOut, Settings } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { Button } from "../ui/button";

export function Navbar() {
  const { isAuthenticated, logout } = useAuth();
  const pathname = usePathname();

  const links = [
    { href: "/notes", label: "Notes", icon: BookOpen },
    { href: "/admin", label: "Admin", icon: LayoutDashboard },
  ];

  return (
    <header className="sticky top-0 z-40 border-b border-gray-200 bg-white">
      <div className="mx-auto flex h-14 max-w-7xl items-center justify-between px-4 sm:px-6">
        <div className="flex items-center gap-6">
          <Link href="/" className="flex items-center gap-2 font-semibold text-gray-900">
            <BookOpen className="h-5 w-5 text-blue-600" />
            <span>AzureNotes</span>
          </Link>
          {isAuthenticated && (
            <nav className="flex items-center gap-1">
              {links.map(({ href, label, icon: Icon }) => (
                <Link
                  key={href}
                  href={href}
                  className={`flex items-center gap-1.5 rounded-md px-3 py-1.5 text-sm font-medium transition-colors ${
                    pathname.startsWith(href)
                      ? "bg-blue-50 text-blue-700"
                      : "text-gray-600 hover:bg-gray-100 hover:text-gray-900"
                  }`}
                >
                  <Icon className="h-4 w-4" />
                  {label}
                </Link>
              ))}
            </nav>
          )}
        </div>
        <div className="flex items-center gap-2">
          {isAuthenticated ? (
            <Button variant="ghost" size="sm" onClick={logout} className="gap-1.5">
              <LogOut className="h-4 w-4" />
              Sign out
            </Button>
          ) : (
            <Link href="/login">
              <Button size="sm">
                <Settings className="h-4 w-4" />
                Configure token
              </Button>
            </Link>
          )}
        </div>
      </div>
    </header>
  );
}
