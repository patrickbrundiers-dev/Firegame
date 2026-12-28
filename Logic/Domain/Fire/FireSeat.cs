namespace FireCommand.Domain.Fire
{
    /// <summary>Ein brennbarer Bereich in einer Wohnung oder einem Hallenabschnitt, etwa Sofa, Teppich oder Schrankwand.</summary>
    public sealed class FireSeat
    {
        internal FireSeat(int index, double share)
        {
            Index = index;
            Share = share;
        }

        public int Index { get; }

        /// <summary>Anteil an der größten Brandleistung der Einheit. Alle Anteile zusammen ergeben 1.</summary>
        public double Share { get; }

        /// <summary>0 brennt nicht, 1 brennt in voller Ausdehnung.</summary>
        public double Burn { get; internal set; }

        /// <summary>0 unversehrt, 1 verkohlt.</summary>
        public double Char { get; internal set; }

        /// <summary>Nässe durch Löschwasser, 1 frisch getroffen. Trocknet langsam, bis dahin entzündet sich der Bereich nicht wieder.</summary>
        public double Wetness { get; internal set; }
    }
}
