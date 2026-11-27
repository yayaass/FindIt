namespace FindIt.Persistence.Entities
{
    public class Category
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public bool IsActive { get; set; }

        public List<Item> Items { get; set; }
    }
}