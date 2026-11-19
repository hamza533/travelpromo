// Paid ad via the Marketing API: (ad video →) campaign → ad set → creative → ad, all PAUSED.
// Reels become video ads; image posts become photo ads. Uses the stored (user/system-user) token,
// which needs the ads_management permission (WhatsApp chat ads also pages_manage_ads).
//
// Two goals:
//   Reach          → OUTCOME_AWARENESS, optimised for reach (the original behaviour).
//   WhatsAppChats  → click-to-WhatsApp: OUTCOME_ENGAGEMENT, destination WHATSAPP, optimised for
//                    conversations; the ad's button opens a WhatsApp chat with the Page's linked number,
//                    pre-filled with the tour message. The Page must have a WhatsApp number linked.
if (!job.createAd) return next();

// Meta expects budgets in the currency's minor unit; these ISO currencies have none.
const ZERO_DECIMAL_CURRENCIES = new Set(['JPY', 'KRW', 'VND', 'CLP', 'ISK', 'PYG']);

const act = job.adAccountId;
const token = job.decryptedMetaToken;
const name = `TravelApp ${job.postId.slice(0, 8)}`;
const chats = job.adGoal === 'WhatsAppChats';
const countries = Array.isArray(job.adCountries) && job.adCountries.length ? job.adCountries : config.adCountries;
// Chat ads don't repeat the WhatsApp link in the text: the button does that job.
const text = job.adCaption ?? job.caption;

// Click-to-WhatsApp pieces (Marketing API, "Ads that click to WhatsApp").
const whatsAppButton = { type: 'WHATSAPP_MESSAGE', value: { app_destination: 'WHATSAPP' } };
const welcomeMessage = {
  type: 'VISUAL_EDITOR',
  version: 2,
  landing_screen_type: 'welcome_message',
  media_type: 'text',
  text_format: {
    customer_action_type: 'autofill_message',
    message: {
      text: job.adGreeting || 'Hi! Thanks for your interest. How can we help you plan your trip?',
      autofill_message: { content: job.adPrefilledMessage || 'Hi! I would like to know more about this tour.' },
    },
  },
};

try {
  // The budget is interpreted in the ad account's billing currency.
  const account = await graph('GET', act, { fields: 'currency' }, token);
  const dailyBudget = Math.round(Number(job.dailyBudget) * (ZERO_DECIMAL_CURRENCIES.has(account.currency) ? 1 : 100));

  // The creative's story: a processed ad video (Reel) or the photo URL itself (image post).
  let storySpec;
  if (job.format === 'Reel') {
    const video = await graph('POST', `${act}/advideos`, { file_url: job.videoUrl, name }, token, GRAPH_VIDEO);
    await waitUntil('Meta to process the ad video', async () => {
      const { status } = await graph('GET', video.id, { fields: 'status' }, token);
      if (status?.video_status === 'error') throw new Error('Meta could not process the ad video.');
      return status?.video_status === 'ready';
    });

    const thumbnails = await graph('GET', `${video.id}/thumbnails`, {}, token);
    const thumbnail = (thumbnails.data ?? []).find((t) => t.is_preferred) ?? thumbnails.data?.[0];
    if (!thumbnail) throw new Error('Meta generated no thumbnail for the ad video.');
    const videoData = { video_id: video.id, image_url: thumbnail.uri, message: text };
    if (chats) Object.assign(videoData, { call_to_action: whatsAppButton, page_welcome_message: welcomeMessage });
    storySpec = { page_id: job.pageId, video_data: videoData };
  } else if (chats) {
    // Image chat ads are link ads pointing at WhatsApp (photo_data can't carry the WhatsApp button).
    storySpec = {
      page_id: job.pageId,
      link_data: {
        link: 'https://api.whatsapp.com/send',
        picture: job.imageUrls[0],
        message: text,
        call_to_action: whatsAppButton,
        page_welcome_message: welcomeMessage,
      },
    };
  } else {
    storySpec = { page_id: job.pageId, photo_data: { url: job.imageUrls[0], caption: text } };
  }

  const campaign = await graph('POST', `${act}/campaigns`, {
    name,
    objective: chats ? 'OUTCOME_ENGAGEMENT' : config.adObjective,
    status: config.adStatus,
    special_ad_categories: [],
    is_adset_budget_sharing_enabled: false,
  }, token);

  const adSet = await graph('POST', `${act}/adsets`, {
    name,
    campaign_id: campaign.id,
    daily_budget: dailyBudget,
    billing_event: 'IMPRESSIONS',
    optimization_goal: chats ? 'CONVERSATIONS' : 'REACH',
    bid_strategy: 'LOWEST_COST_WITHOUT_CAP',
    ...(chats ? { destination_type: 'WHATSAPP', promoted_object: { page_id: job.pageId } } : {}),
    targeting: { geo_locations: { countries }, age_min: 18 },
    status: config.adStatus,
  }, token);

  const creative = await graph('POST', `${act}/adcreatives`, {
    name,
    object_story_spec: storySpec,
  }, token);

  const ad = await graph('POST', `${act}/ads`, {
    name,
    adset_id: adSet.id,
    creative: { creative_id: creative.id },
    status: config.adStatus,
  }, token);

  return withResult('metaAdId', ad.id);
} catch (error) {
  // Meta's wording for a Page without a linked WhatsApp number is technical; say what to do instead.
  if (chats && /whatsapp/i.test(String(error?.message ?? ''))) {
    return withError('Ads', new Error(`WhatsApp chat ad: link a WhatsApp number to your Facebook Page (Page settings → WhatsApp), then try again. Meta said: ${error.message}`));
  }
  return withError('Ads', error);
}
