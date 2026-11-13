// The style reading, from the agency's own AI model (when it's set for media tagging).
const { job: aiJob } = $('Prepare sample').first().json;
const aiRequest = { agencyId: aiJob.agencyId, task: 'Tagging', request: $('Build vision request').first().json.visionRequest };
