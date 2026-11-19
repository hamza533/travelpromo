'use client';

/**
 * Meta's WhatsApp signup popup (Embedded Signup). Loads Facebook's script once, opens the popup
 * and resolves with the one-time code plus the business account and number the person picked.
 * The code expires in about 30 seconds, so post it to the server straight away.
 */

type FacebookLoginResponse = { authResponse?: { code?: string } | null; status?: string };
type FacebookSdk = {
  init: (options: { appId: string; autoLogAppEvents: boolean; xfbml: boolean; version: string }) => void;
  login: (callback: (response: FacebookLoginResponse) => void, options: Record<string, unknown>) => void;
};

declare global {
  interface Window {
    FB?: FacebookSdk;
    fbAsyncInit?: () => void;
  }
}

const SDK_URL = 'https://connect.facebook.net/en_US/sdk.js';
const SDK_VERSION = 'v24.0';
let loading: Promise<FacebookSdk> | null = null;

function loadSdk(appId: string): Promise<FacebookSdk> {
  if (window.FB) return Promise.resolve(window.FB);
  loading ??= new Promise<FacebookSdk>((resolve, reject) => {
    window.fbAsyncInit = () => {
      window.FB!.init({ appId, autoLogAppEvents: true, xfbml: false, version: SDK_VERSION });
      resolve(window.FB!);
    };
    const script = document.createElement('script');
    script.src = SDK_URL;
    script.async = true;
    script.defer = true;
    script.crossOrigin = 'anonymous';
    script.onerror = () => {
      loading = null;
      reject(new Error('Facebook’s sign-in window couldn’t load. Check your connection or ad blocker and try again.'));
    };
    document.body.appendChild(script);
  });
  return loading;
}

export type WhatsAppSignup = { code: string; wabaId: string; phoneNumberId: string; businessId: string | null; phoneApp: boolean };

type SignupMessage = {
  type?: string;
  event?: string;
  data?: { phone_number_id?: string; waba_id?: string; business_id?: string; error_message?: string };
};

export async function launchWhatsAppSignup(appId: string, configId: string): Promise<WhatsAppSignup> {
  const FB = await loadSdk(appId);
  return new Promise<WhatsAppSignup>((resolve, reject) => {
    let session: { wabaId: string; phoneNumberId: string; businessId: string | null; phoneApp: boolean } | null = null;
    let code: string | null = null;
    let settled = false;

    const finish = () => {
      if (settled || !session || !code) return;
      settled = true;
      window.removeEventListener('message', onMessage);
      resolve({ code, ...session });
    };
    const fail = (message: string) => {
      if (settled) return;
      settled = true;
      window.removeEventListener('message', onMessage);
      reject(new Error(message));
    };

    // The popup reports which business account and number were chosen through postMessage.
    const onMessage = (event: MessageEvent) => {
      if (typeof event.origin !== 'string' || !/(^|\.)facebook\.com$/.test(new URL(event.origin).hostname)) return;
      let data: SignupMessage;
      try {
        data = typeof event.data === 'string' ? JSON.parse(event.data) : event.data;
      } catch {
        return;
      }
      if (data?.type !== 'WA_EMBEDDED_SIGNUP') return;
      if (data.event === 'CANCEL') return fail('WhatsApp setup was closed before it finished.');
      if (data.event === 'ERROR') return fail(data.data?.error_message ?? 'WhatsApp setup ran into a problem. Try again.');
      if (data.data?.waba_id && data.data.phone_number_id) {
        session = {
          wabaId: data.data.waba_id,
          phoneNumberId: data.data.phone_number_id,
          businessId: data.data.business_id ?? null,
          phoneApp: data.event === 'FINISH_WHATSAPP_BUSINESS_APP_ONBOARDING',
        };
        finish();
      }
    };
    window.addEventListener('message', onMessage);

    FB.login(
      (response) => {
        code = response.authResponse?.code ?? null;
        if (!code) return fail('WhatsApp setup was closed before it finished.');
        finish();
        // The session message normally arrives first; give it a moment if it hasn't.
        setTimeout(() => !settled && fail('WhatsApp didn’t say which number was connected. Try again.'), 8_000);
      },
      { config_id: configId, response_type: 'code', override_default_response_type: true, extras: { version: 'v5', setup: {} } },
    );
  });
}
