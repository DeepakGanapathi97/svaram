'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { LayoutDashboard, Users, MessageSquare, Package, Megaphone } from 'lucide-react';

const ITEMS = [
  { name: 'Overview', href: '/admin', icon: LayoutDashboard },
  { name: 'Users', href: '/admin/users', icon: Users },
  { name: 'Feedback', href: '/admin/feedback', icon: MessageSquare },
  { name: 'Releases', href: '/admin/releases', icon: Package },
  { name: 'Notices', href: '/admin/notices', icon: Megaphone },
];

export function AdminNav({ basePath = '' }: { basePath?: string }) {
  const pathname = usePathname() ?? '';
  return (
    <nav aria-label="Admin" className="-mx-1 flex gap-1 overflow-x-auto px-1 md:mx-0 md:flex-col md:overflow-visible md:px-0">
      {ITEMS.map(({ name, href, icon: Icon }) => {
        const target = `${basePath}${href}`;
        const active = href === '/admin' ? pathname === target : pathname.startsWith(target);
        return (
          <Link
            key={href}
            href={target}
            aria-current={active ? 'page' : undefined}
            className={`sv-control flex shrink-0 items-center gap-2 rounded-sv-compact px-2.5 py-2 transition-colors duration-150 ease-sv ${
              active ? 'bg-sv-raised text-sv-ink sv-control-strong' : 'text-sv-ink2 hover:bg-sv-raised hover:text-sv-ink'
            }`}
          >
            <Icon size={16} strokeWidth={1.5} aria-hidden />
            <span>{name}</span>
          </Link>
        );
      })}
    </nav>
  );
}
