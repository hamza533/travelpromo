// Organic Instagram post per format: create container(s) → wait until Meta has processed them →
// publish. Instagram only accepts JPEG images and fetches them from the public URLs.
//   Reel      → REELS container (video_url)
//   ImagePost → image container (image_url + caption)
//   Carousel  → one carousel-item container per slide, then a CAROUSEL container
//   Story     → STORIES container (image_url, no caption)
if (!job.publishToInstagram || !job.instagramAccountId) return next();

const ig = job.instagramAccountId;

async function waitForContainer(id, what) {
  await waitUntil(`Instagram to process the ${what}`, async () => {
    const { status_code: status, status: detail } = await graph('GET', id, { fields: 'status_code,status' }, state.pageToken);
    if (status === 'ERROR' || status === 'EXPIRED') throw new Error(`${what} processing ${status}: ${detail ?? 'no details'}`);
    return status === 'FINISHED';
  });
}

try {
  let container;
  switch (job.format) {
    case 'Reel':
      container = await graph('POST', `${ig}/media`, { media_type: 'REELS', video_url: job.videoUrl, caption: job.instagramCaption ?? job.caption, share_to_feed: true }, state.pageToken);
      await waitForContainer(container.id, 'Reel');
      break;
    case 'ImagePost':
      container = await graph('POST', `${ig}/media`, { image_url: job.imageUrls[0], caption: job.instagramCaption ?? job.caption }, state.pageToken);
      await waitForContainer(container.id, 'image');
      break;
    case 'Carousel': {
      const children = [];
      for (const url of job.imageUrls) {
        const child = await graph('POST', `${ig}/media`, { image_url: url, is_carousel_item: true }, state.pageToken);
        await waitForContainer(child.id, 'carousel slide');
        children.push(child.id);
      }
      container = await graph('POST', `${ig}/media`, { media_type: 'CAROUSEL', children: children.join(','), caption: job.instagramCaption ?? job.caption }, state.pageToken);
      await waitForContainer(container.id, 'carousel');
      break;
    }
    case 'Story':
      container = await graph('POST', `${ig}/media`, { media_type: 'STORIES', image_url: job.imageUrls[0] }, state.pageToken);
      await waitForContainer(container.id, 'story');
      break;
    default:
      return withError('Instagram', new Error(`Unsupported format ${job.format}`));
  }

  const media = await graph('POST', `${ig}/media_publish`, { creation_id: container.id }, state.pageToken);
  return withResult('instagramMediaId', media.id);
} catch (error) {
  return withError('Instagram', error);
}
