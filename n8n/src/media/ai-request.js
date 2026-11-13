// Tags and description for this upload, from the agency's own AI model.
const { job: aiJob } = $('Prepare media').first().json;
const aiRequest = { agencyId: aiJob.agencyId, task: 'Tagging', request: $('Build vision request').first().json.visionRequest };
