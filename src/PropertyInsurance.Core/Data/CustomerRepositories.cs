using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Data
{
    public sealed class CustomerRepository
    {
        private const string Columns = "id, first_name, last_name, date_of_birth, postal_code, email, created_utc";

        public long Insert(UnitOfWork uow, Customer c, DateTime nowUtc)
        {
            Cmd.Execute(uow,
                "INSERT INTO customer (first_name, last_name, date_of_birth, postal_code, email, created_utc) " +
                "VALUES (@first, @last, @dob, @postal, @email, @created);",
                "@first", c.FirstName.Trim(), "@last", c.LastName.Trim(), "@dob", Sql.Date(c.DateOfBirth),
                "@postal", c.PostalCode.Trim(), "@email", Cmd.NullIfBlank(c.Email), "@created", Sql.Utc(nowUtc));
            return Cmd.LastInsertId(uow);
        }

        public Customer Get(UnitOfWork uow, long id)
        {
            return Cmd.ReadOne(uow, "SELECT " + Columns + " FROM customer WHERE id = @id;", Map, "@id", id);
        }

        /// <summary>Bounded search. The text is matched with LIKE against name and postal code only.</summary>
        public List<Customer> Search(UnitOfWork uow, string text, int limit)
        {
            string pattern = "%" + (text ?? string.Empty).Trim().Replace("%", string.Empty).Replace("_", string.Empty) + "%";
            return Cmd.ReadAll(uow,
                "SELECT " + Columns + " FROM customer " +
                "WHERE last_name LIKE @p OR first_name LIKE @p OR postal_code LIKE @p " +
                "ORDER BY last_name, first_name, id LIMIT @limit;",
                Map, "@p", pattern, "@limit", limit);
        }

        /// <summary>Same last name, date of birth and postal code is treated as a probable duplicate.</summary>
        public bool ProbableDuplicateExists(UnitOfWork uow, Customer c, long excludeId)
        {
            long n = Cmd.Count(uow,
                "SELECT COUNT(*) FROM customer WHERE last_name = @last COLLATE NOCASE AND date_of_birth = @dob " +
                "AND postal_code = @postal AND id <> @exclude;",
                "@last", c.LastName.Trim(), "@dob", Sql.Date(c.DateOfBirth), "@postal", c.PostalCode.Trim(), "@exclude", excludeId);
            return n > 0;
        }

        public void Update(UnitOfWork uow, Customer c)
        {
            Cmd.Execute(uow,
                "UPDATE customer SET first_name = @first, last_name = @last, date_of_birth = @dob, " +
                "postal_code = @postal, email = @email WHERE id = @id;",
                "@first", c.FirstName.Trim(), "@last", c.LastName.Trim(), "@dob", Sql.Date(c.DateOfBirth),
                "@postal", c.PostalCode.Trim(), "@email", Cmd.NullIfBlank(c.Email), "@id", c.Id);
        }

        public static Customer Map(SqliteDataReader r)
        {
            return new Customer
            {
                Id = r.GetInt64(0),
                FirstName = r.GetString(1),
                LastName = r.GetString(2),
                DateOfBirth = Sql.ParseDate(r.GetString(3)),
                PostalCode = r.GetString(4),
                Email = Cmd.NullableText(r, 5),
                CreatedUtc = Sql.ParseUtc(r.GetString(6))
            };
        }
    }

    public sealed class PropertyRepository
    {
        private const string Columns = "id, customer_id, address, postal_code, construction, protection_class, roof_age_years";

        public long Insert(UnitOfWork uow, Property p)
        {
            Cmd.Execute(uow,
                "INSERT INTO property (customer_id, address, postal_code, construction, protection_class, roof_age_years) " +
                "VALUES (@cust, @addr, @postal, @constr, @prot, @roof);",
                "@cust", p.CustomerId, "@addr", p.Address.Trim(), "@postal", p.PostalCode.Trim(),
                "@constr", p.Construction, "@prot", p.ProtectionClass, "@roof", p.RoofAgeYears);
            return Cmd.LastInsertId(uow);
        }

        public Property Get(UnitOfWork uow, long id)
        {
            return Cmd.ReadOne(uow, "SELECT " + Columns + " FROM property WHERE id = @id;", Map, "@id", id);
        }

        public List<Property> ListForCustomer(UnitOfWork uow, long customerId)
        {
            return Cmd.ReadAll(uow, "SELECT " + Columns + " FROM property WHERE customer_id = @cust ORDER BY id;",
                Map, "@cust", customerId);
        }

        public static Property Map(SqliteDataReader r)
        {
            return new Property
            {
                Id = r.GetInt64(0),
                CustomerId = r.GetInt64(1),
                Address = r.GetString(2),
                PostalCode = r.GetString(3),
                Construction = r.GetString(4),
                ProtectionClass = r.GetInt32(5),
                RoofAgeYears = r.GetInt32(6)
            };
        }
    }
}
