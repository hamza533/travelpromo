// One item per render job, in the backend's order (quick image formats first). Each item has the
// shape the generation workflow's render loop expects: { concept, format, renderRequest }.
const { job } = $('Prepare job').first().json;
const jobs = Array.isArray(job.jobs) ? job.jobs : [];
if (jobs.length === 0) throw new Error('No posts to render.');
return jobs.map((j) => ({ json: j }));
