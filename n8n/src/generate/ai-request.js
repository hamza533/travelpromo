// Copy for this round, written by the agency's own AI model.
const { job: aiJob, geminiRequest: aiGeminiRequest } = $('Prepare job').first().json;
const aiRequest = { agencyId: aiJob.agencyId, task: 'Copy', request: aiGeminiRequest };
