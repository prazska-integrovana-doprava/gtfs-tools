using CsvSerializer.Attributes;

namespace JdfModel
{
    /// <summary>
    /// Oznacniky.txt
    /// </summary>
    public class StopPole
    {
        /// <summary>
        /// Číslo zastávky - povinné číslo
        /// </summary>
        [CsvField("", 1, CsvFieldPostProcess.Quote)]
        public int StopId { get; set; }

        /// <summary>
        /// Kód označníku - povinné číslo
        /// </summary>
        [CsvField("", 2, CsvFieldPostProcess.Quote)]
        public int StopPoleId { get; set; }

        /// <summary>
        /// Název - nepovinný text
        /// </summary>
        [CsvField("", 3, CsvFieldPostProcess.Quote)]
        public string Name { get; set; }

        /// <summary>
        /// Směr/popis - nepovinný text
        /// </summary>
        [CsvField("", 4, CsvFieldPostProcess.Quote)]
        public string Description { get; set; }

        /// <summary>
        /// Stanoviště - nepovinný text, označení pro veřejnost
        /// </summary>
        [CsvField("", 5, CsvFieldPostProcess.Quote)]
        public string PlatformCode { get; set; }
    }
}
