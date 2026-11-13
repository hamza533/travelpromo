// Organic Facebook Page post per format. Meta downloads the files from the given URLs itself,
// so they must be publicly reachable — not localhost.
//   Reel      → /videos (file_url)
//   ImagePost → /photos (url + message)
//   Carousel  → unpublished /photos per slide, then one /feed post with attached_media
//   Story     → unpublished /photos, then /photo_stories
if (!job.publishToFacebook) return next();

const unpublishedPhoto = async (url) =>
  (await graph('POST', `${job.pageId}/photos`, { url, published: false }, state.pageToken)).id;

try {
  switch (job.format) {
    case 'Reel': {
      const video = await graph('POST', `${job.pageId}/videos`, { file_url: job.videoUrl, description: job.caption }, state.pageToken, GRAPH_VIDEO);
      return withResult('facebookPostId', video.post_id ?? video.id);
    }
    case 'ImagePost': {
      const photo = await graph('POST', `${job.pageId}/photos`, { url: job.imageUrls[0], message: job.caption }, state.pageToken);
      return withResult('facebookPostId', photo.post_id ?? photo.id);
    }
    case 'Carousel': {
      const ids = [];
      for (const url of job.imageUrls) ids.push(await unpublishedPhoto(url));
      const post = await graph('POST', `${job.pageId}/feed`, {
        message: job.caption,
        attached_media: ids.map((id) => ({ media_fbid: id })),
      }, state.pageToken);
      return withResult('facebookPostId', post.id);
    }
    case 'Story': {
      const photoId = await unpublishedPhoto(job.imageUrls[0]);
      const story = await graph('POST', `${job.pageId}/photo_stories`, { photo_id: photoId }, state.pageToken);
      return withResult('facebookPostId', story.post_id ?? story.id ?? photoId);
    }
    default:
      return withError('Facebook', new Error(`Unsupported format ${job.format}`));
  }
} catch (error) {
  return withError('Facebook', error);
}
