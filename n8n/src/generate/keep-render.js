// Back into the render loop: the renderer's answer (not the callback's), so the loop's "done"
// output lists one render result per job for the final callback. Whatever post-ready answered.
return [{ json: $('Render video').first().json }];
