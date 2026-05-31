namespace PMS.SharedKernel.Dtos;

public class AttributeDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public class CategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<AttributeDto> Attributes { get; set; } = new();
}
