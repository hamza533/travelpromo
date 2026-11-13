import type { Metadata } from 'next';
import { AiModelForm } from '@/features/settings/components/ai-model-form';

export const metadata: Metadata = { title: 'AI model' };

export default function AiModelSettingsPage() {
  return <AiModelForm />;
}
