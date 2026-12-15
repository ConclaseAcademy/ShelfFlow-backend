using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Enums
{

    public enum StaffPermissionType
    {
        ProductsView = 1,
        ProductsCreate = 2,
        ProductsEdit = 3,
        ProductsDelete = 4,

        SalesView = 5,
        SalesCreate = 6,
        SalesEdit = 7,
        SalesDelete = 8,

        StockView = 9,
        StockManage = 10,

        ReportsView = 11,

        StaffView = 12,
        StaffManage = 13
           
    }

}
