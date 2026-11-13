// Page posts need a Page access token. If the stored token is a user (or system-user) token,
// exchange it for the Page's token; if it's already a Page token, keep it as is.
let pageToken = job.decryptedMetaToken;
try {
  const page = await graph('GET', job.pageId, { fields: 'access_token' }, job.decryptedMetaToken);
  if (page.access_token) pageToken = page.access_token;
} catch {
  // Already a Page token, or the user token lacks pages_show_list — later steps report the real error.
}

return next({ pageToken });
