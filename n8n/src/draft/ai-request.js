// The tour draft, from the agency's own AI model.
const { job: aiJob, geminiRequest: aiGeminiRequest } = $('Prepare draft').first().json;
const aiRequest = { agencyId: aiJob.agencyId, task: 'Draft', request: aiGeminiRequest };
