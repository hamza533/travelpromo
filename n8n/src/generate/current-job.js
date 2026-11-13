// The render job this loop pass works on, passed through unchanged. Later loop steps read it as
// $('Current job').first() (the loop node itself has two outputs, which makes it awkward to read).
return [{ json: $input.first().json }];
