using System;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CoinBucket.Modules.Identity.Infrastructure.Database.Migrations
{
    [DbContext(typeof(IdentityModuleDbContext))]
    [Migration("20261129160000_AddLoginHistory")]
    partial class AddLoginHistory
    {
        /// <inheritdoc />
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            new IdentityModuleDbContextModelSnapshot().GetType()
                .GetMethod("BuildModel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(new IdentityModuleDbContextModelSnapshot(), new object[] { modelBuilder });
#pragma warning restore 612, 618
        }
    }
}
