// Builds the content-ready callback once every render is done. Its input is the render loop's
// "done" output: one renderer answer per job, in job order. Most posts already reached the API one
// at a time (post-ready); this list repeats them all so nothing is lost if one of those failed.
// Partial success still reports what rendered; zero renders reports a failure.
const { job } = $('Prepare job').first().json;
const jobs = $('Assemble render jobs').all().map((i) => i.json);
const renders = $input.all().map((i) => i.json);

const posts = [];
const failures = [];

jobs.forEach((renderJob, i) => {
  const result = renders[i] ?? {};
  const post = postFromRender(renderJob, result);
  if (post) posts.push(post);
  else failures.push(`${renderJob.concept.concept} ${renderJob.format ?? 'Reel'}: ${renderFailure(result)}`);
});

const payload = {
  campaignId: job.campaignId,
  generationRound: job.generationRound,
  succeeded: posts.length > 0,
  error: failures.length > 0
    ? `${posts.length > 0 ? 'Some renders failed' : 'All renders failed'}: ${failures.join('; ')}`.slice(0, 2000)
    : null,
  posts,
  ...aiClipSummary(),
};

return [{ json: { payload } }];
