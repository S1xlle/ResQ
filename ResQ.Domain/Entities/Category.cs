namespace ResQ.Domain.Entities;

// Categories table – types of incidents (Road damage, Flooding, ...).
public class Category
{
    // PK – unique number of the category.
    public int CategoryId { get; set; }

    // Name, e.g. "Road Damage".
    public string CategoryName { get; set; } = "";

    // Optional description.
    public string? Description { get; set; }

    // false = hidden from citizens (admin turned it off).
    public bool IsActive { get; set; } = true;

    // Navigation: incidents of this category (one category -> many incidents).
    public ICollection<Incident> Incidents { get; set; } = new List<Incident>();
}
