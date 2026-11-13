// Inside the render loop: the post that just rendered, for the post-ready callback, so the studio
// shows it right away. A failed render sends `post: null` (the loop must always continue).
const { job } = $('Prepare job').first().json;
const renderJob = $('Current job').first().json;
const result = $input.first().json;

return [{
  json: {
    payload: {
      campaignId: job.campaignId,
      generationRound: job.generationRound,
      post: postFromRender(renderJob, result),
    },
  },
}];
