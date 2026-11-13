import { redirect } from 'next/navigation';

// The brand kit moved into Settings; keep old links working.
export default function BrandKitRedirect() {
  redirect('/settings/brand');
}
