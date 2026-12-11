namespace PSI1.Api.Models;

// Saved in the database as a number, so new categories are added only at the end and existing ones are never reordered or removed.
public enum Category
{
    Nature,
    Culture,
    Food,
    Travel,
    Work,
    Health,
    Home,
    Shopping,
    Education,
    Technology,
    Sports,
    Family
}
