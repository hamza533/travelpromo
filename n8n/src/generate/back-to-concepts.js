// After the AI clip branch: continue the main flow with one item per concept again, so the
// stock searches (and the index-aligned assembly) see exactly the items they expect.
return $('Split concepts').all().map((item, i) => ({ json: item.json, pairedItem: { item: 0 } }));
