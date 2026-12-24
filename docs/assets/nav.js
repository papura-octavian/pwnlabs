// pwnlabs docs: the ONE place that lists the pages.
// To add a page: copy _template.html to a new file, then add one line to a group below.
// The sidebar, the "previous / next" links and the page order all come from this list.
window.PWNLABS_DOCS = {
  repo: 'https://github.com/papura-octavian/pwnlabs',
  branch: 'main',
  // Paths that begin with "pwnlabs-rooms/" are files of this repository.
  roomsRepo: 'https://github.com/papura-octavian/pwnlabs-rooms',
  // The commit the docs were last checked against. Update it when you refresh the docs.
  snapshot: { commit: 'ebe8663', date: { en: 'December 2026', ro: 'decembrie 2026' } },

  groups: [
    { en: 'Start', ro: 'Start', pages: [
      { file: 'index.html', en: 'Overview', ro: 'Privire de ansamblu' },
      { file: 'setup.html', en: 'Run it locally', ro: 'Rulare locala' },
    ] },
    { en: 'Backend', ro: 'Backend', pages: [
      { file: 'architecture.html', en: 'Architecture', ro: 'Arhitectura' },
      { file: 'database.html', en: 'Database', ro: 'Baza de date' },
      { file: 'api.html', en: 'API reference', ro: 'Referinta API' },
    ] },
    { en: 'Features, end to end', ro: 'Functionalitati, cap-coada', pages: [
      { file: 'auth.html', en: 'Authentication', ro: 'Autentificare' },
      { file: 'labs.html', en: 'Labs and Docker', ro: 'Lab-uri si Docker' },
      { file: 'classes.html', en: 'Classes', ro: 'Clase' },
    ] },
    { en: 'Frontend', ro: 'Frontend', pages: [
      { file: 'frontend.html', en: 'Angular client', ro: 'Clientul Angular' },
    ] },
    { en: 'Quality', ro: 'Calitate', pages: [
      { file: 'testing.html', en: 'Testing', ro: 'Testare' },
      { file: 'security.html', en: 'Security', ro: 'Securitate' },
    ] },
    { en: 'Thesis', ro: 'Licenta', pages: [
      { file: 'roadmap.html', en: 'Status and roadmap', ro: 'Stadiu si plan' },
      { file: 'defense.html', en: 'Defense prep', ro: 'Pregatire sustinere' },
      { file: 'glossary.html', en: 'Glossary and links', ro: 'Glosar si linkuri' },
    ] },
  ],
};
