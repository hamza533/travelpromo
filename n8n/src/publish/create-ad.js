// Paid ad via the Marketing API: (ad video →) campaign → ad set → creative → ad, all PAUSED.
// Reels become video ads; image posts become photo ads. Uses the stored (user/system-user) token,
// which needs the ads_management permission.
if (!job.createAd) return next();

// Meta expects budgets in the currency's minor unit; these ISO currencies have none.
const ZERO_DECIMAL_CURRENCIES = new Set(['JPY', 'KRW', 'VND', 'CLP', 'ISK', 'PYG']);

const act = job.adAccountId;
const token = job.decryptedMetaToken;
const name = `TravelApp ${job.postId.slice(0, 8)}`;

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
    storySpec = { page_id: job.pageId, video_data: { video_id: video.id, image_url: thumbnail.uri, message: job.caption } };
  } else {
    storySpec = { page_id: job.pageId, photo_data: { url: job.imageUrls[0], caption: job.caption } };
  }

  const campaign = await graph('POST', `${act}/campaigns`, {
    name,
    objective: config.adObjective,
    status: config.adStatus,
    special_ad_categories: [],
    is_adset_budget_sharing_enabled: false,
  }, token);

  const adSet = await graph('POST', `${act}/adsets`, {
    name,
    campaign_id: campaign.id,
    daily_budget: dailyBudget,
    billing_event: 'IMPRESSIONS',
    optimization_goal: 'REACH',
    bid_strategy: 'LOWEST_COST_WITHOUT_CAP',
    targeting: { geo_locations: { countries: config.adCountries }, age_min: 18 },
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
  return withError('Ads', error);
}
