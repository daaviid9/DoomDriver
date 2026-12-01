using System;
using UnityEngine;

namespace DoomDriver.Economy
{
    public enum BillCategory
    {
        Rent,
        Fine,
        Subscription,
        Loan,
        Utility,
        Other
    }

    /// <summary>
    /// Data structure representing a single bill or living expense item.
    /// Serializable for persistence via JSON or PlayerPrefs.
    /// </summary>
    [Serializable]
    public class BillItem
    {
        [SerializeField] private string id;
        [SerializeField] private string title;
        [SerializeField] private float cost;
        [SerializeField] private string description;
        [SerializeField] private BillCategory category;
        [SerializeField] private int dueDay;
        [SerializeField] private bool isPaid;
        [SerializeField] private bool isMandatory;

        public string Id => id;
        public string Title => title;
        public float Cost => cost;
        public string Description => description;
        public BillCategory Category => category;
        public int DueDay => dueDay;
        public bool IsPaid => isPaid;
        public bool IsMandatory => isMandatory;

        public BillItem(string id, string title, float cost, string description, BillCategory category, int dueDay, bool isMandatory = false)
        {
            this.id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;
            this.title = title;
            this.cost = cost;
            this.description = description;
            this.category = category;
            this.dueDay = dueDay;
            this.isPaid = false;
            this.isMandatory = isMandatory;
        }

        public void MarkAsPaid()
        {
            isPaid = true;
        }

        public void SetPaid(bool paid)
        {
            isPaid = paid;
        }

        /// <summary>
        /// Stacks a new charge and a late payment fee onto an existing unpaid bill,
        /// disclosing the breakdown in the statement description.
        /// </summary>
        public void StackCharge(float additionalCost, float lateFee, int newDueDay)
        {
            float previousBalance = cost;
            cost = previousBalance + additionalCost + lateFee;
            dueDay = newDueDay;
            isPaid = false;
            description = $"OVERDUE! Prev: \u20AC{previousBalance:F2} + New: \u20AC{additionalCost:F2} + Late Fee: \u20AC{lateFee:F2}.";
        }
    }
}
