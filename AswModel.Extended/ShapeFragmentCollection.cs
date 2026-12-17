namespace AswModel.Extended
{
    /// <summary>
    /// Databáze tras v mezizastávkových úsecích (odpovídá chronometrážím z ASW JŘ)
    /// </summary>
    public class ShapeFragmentCollection : BaseCollectionOfVersionedItems<ShapeFragmentDescriptor, ShapeFragment>
    {
        public ShapeFragmentCollection(bool preferSecondDay) : base(preferSecondDay)
        {
        }
    }
}
