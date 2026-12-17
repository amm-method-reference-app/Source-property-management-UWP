using System;
using System.Collections.Generic;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Rules;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    /// <summary>Customer and property maintenance with validation, duplicate detection, and audit.</summary>
    public sealed class CustomerService : ServiceBase
    {
        private readonly CustomerRepository _customers = new CustomerRepository();
        private readonly PropertyRepository _properties = new PropertyRepository();
        private readonly PolicyRepository _policies = new PolicyRepository();
        private readonly AppSettings _settings;

        public CustomerService(Database db, IClock clock, AppSettings settings) : base(db, clock)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        /// <summary>Creates a customer. Throws ArgumentException with a user-safe message if validation fails or a probable duplicate exists.</summary>
        public long CreateCustomer(Session session, Customer customer, bool allowDuplicate)
        {
            string error = Validation.ValidateCustomer(customer, Clock.Today);
            if (error != null) throw new ArgumentException(error);

            return Write(session, Permission.CustomerWrite, "CREATE_CUSTOMER", "customer", uow =>
            {
                if (!allowDuplicate && _customers.ProbableDuplicateExists(uow, customer, 0))
                {
                    throw new ArgumentException("A customer with the same last name, date of birth and postal code already exists.");
                }
                long id = _customers.Insert(uow, customer, Clock.UtcNow);
                return Tuple.Create(id, id.ToString());
            });
        }

        public long AddProperty(Session session, Property property)
        {
            string error = Validation.ValidateProperty(property);
            if (error != null) throw new ArgumentException(error);

            return Write(session, Permission.CustomerWrite, "ADD_PROPERTY", "property", uow =>
            {
                if (_customers.Get(uow, property.CustomerId) == null) throw new ArgumentException("Customer not found.");
                long id = _properties.Insert(uow, property);
                return Tuple.Create(id, id.ToString());
            });
        }

        public void UpdateCustomer(Session session, Customer customer, bool allowDuplicate)
        {
            string error = Validation.ValidateCustomer(customer, Clock.Today);
            if (error != null) throw new ArgumentException(error);

            Write(session, Permission.CustomerWrite, "UPDATE_CUSTOMER", "customer", uow =>
            {
                if (_customers.Get(uow, customer.Id) == null) throw new ArgumentException("Customer not found.");
                if (!allowDuplicate && _customers.ProbableDuplicateExists(uow, customer, customer.Id))
                {
                    throw new ArgumentException("Another customer has the same last name, date of birth and postal code.");
                }
                _customers.Update(uow, customer);
                return Tuple.Create(true, customer.Id.ToString());
            });
        }

        public List<Customer> Search(Session session, string text)
        {
            Authorization.Require(session, Permission.ReportExport);
            int limit = _settings.MaxSearchResults;
            return Read(uow => _customers.Search(uow, text, limit));
        }

        public Customer Get(Session session, long id)
        {
            Authorization.Require(session, Permission.ReportExport);
            return Read(uow => _customers.Get(uow, id));
        }

        public List<Property> PropertiesFor(Session session, long customerId)
        {
            Authorization.Require(session, Permission.ReportExport);
            return Read(uow => _properties.ListForCustomer(uow, customerId));
        }

        public List<Policy> PoliciesFor(Session session, long customerId)
        {
            Authorization.Require(session, Permission.ReportExport);
            return Read(uow => _policies.ListForCustomer(uow, customerId));
        }
    }
}
