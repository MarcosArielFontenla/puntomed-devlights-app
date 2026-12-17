export function PublicFooter() {
  return (
    <footer className="bg-light-surface-container-lowest border-t border-light-outline-variant">
      <div className="max-w-[1280px] mx-auto px-page-margin py-gutter-lg flex flex-col items-center text-center gap-1">
        <span className="font-headline text-title-md text-light-primary">PuntoMed</span>
        <p className="font-body text-body-sm text-light-on-surface-variant">
          Proyecto académico con datos ficticios. Ante una urgencia médica, llamá al 107 (SAME).
        </p>
      </div>
    </footer>
  )
}
