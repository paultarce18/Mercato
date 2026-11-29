namespace Mercato.Api.Controllers;

/// <summary>
/// The JSON body of POST api/v1/categories. Kept separate from the command so that
/// the HTTP contract and the application message can change independently.
/// </summary>
public sealed record CreateCategoryRequest(string Name);



// THIS RECORD is the same thing as:
//public sealed class CreateCategoryRequest : IEquatable<CreateCategoryRequest>
//{
//    public CreateCategoryRequest(string Name)          // constructor from the (...) list
//    {
//        this.Name = Name;
//    }

//    public string Name { get; init; }                  // read-only after creation

//    public void Deconstruct(out string Name) => Name = this.Name;   // var (name) = request;

//    // Value equality: two requests with the same Name are Equals / ==
//    public bool Equals(CreateCategoryRequest? other) => other is not null && Name == other.Name;
//    public override bool Equals(object? obj) => Equals(obj as CreateCategoryRequest);
//    public override int GetHashCode() => HashCode.Combine(Name);
//    public static bool operator ==(CreateCategoryRequest? a, CreateCategoryRequest? b) => Equals(a, b);
//    public static bool operator !=(CreateCategoryRequest? a, CreateCategoryRequest? b) => !Equals(a, b);

//    public override string ToString() => $"CreateCategoryRequest {{ Name = {Name} }}";
//    // plus support for: request with { Name = "Books" }
//}

// Plain Class vs Record :
//            RECORD                              CLASS
// Equality	by value (same Name ⇒ equal)	   by reference
// 
