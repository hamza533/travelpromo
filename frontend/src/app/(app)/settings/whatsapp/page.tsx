import type { Metadata } from 'next';
import { WhatsAppSettingsForm } from '@/features/whatsapp/components/whatsapp-settings-form';

export const metadata: Metadata = { title: 'WhatsApp' };

export default function WhatsAppSettingsPage() {
  return <WhatsAppSettingsForm />;
}
