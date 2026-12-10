using HrApp.Models;
using Microsoft.Data.Sqlite;

namespace HrApp.Data;

/// <summary>Репозиторий подразделений (отделов).</summary>
public sealed class DepartmentRepository(Db db)
{
    public List<Department> GetAll()
    {
        var list = new List<Department>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT d.id, d.name, d.parent_id, p.name
            FROM departments d
            LEFT JOIN departments p ON p.id = d.parent_id
            ORDER BY COALESCE(d.parent_id, 0), d.name
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Department
            {
                Id = r.GetInt32(0),
                Name = r.GetString(1),
                ParentId = r.IsDBNull(2) ? null : r.GetInt32(2),
                ParentName = r.IsDBNull(3) ? null : r.GetString(3)
            });
        }
        return list;
    }

    public int Add(Department dept)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO departments(name, parent_id) VALUES($n, $p); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", dept.Name.Trim());
        cmd.Parameters.AddWithValue("$p", dept.ParentId.HasValue ? dept.ParentId.Value : DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Update(Department dept)
    {
        if (dept.ParentId == dept.Id)
            throw new InvalidOperationException("Отдел не может быть родителем самого себя.");

        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE departments SET name = $n, parent_id = $p WHERE id = $id";
        cmd.Parameters.AddWithValue("$n", dept.Name.Trim());
        cmd.Parameters.AddWithValue("$p", dept.ParentId.HasValue ? dept.ParentId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$id", dept.Id);
        cmd.ExecuteNonQuery();
    }

    public void Delete(int id)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM departments WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }
}

/// <summary>Репозиторий справочника должностей.</summary>
public sealed class PositionRepository(Db db)
{
    public List<Position> GetAll()
    {
        var list = new List<Position>();
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, category, salary_min, salary_max FROM positions ORDER BY category, name";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Position
            {
                Id = r.GetInt32(0),
                Name = r.GetString(1),
                Category = r.GetString(2),
                SalaryMin = r.GetDecimal(3),
                SalaryMax = r.GetDecimal(4)
            });
        }
        return list;
    }

    public int Add(Position pos)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO positions(name, category, salary_min, salary_max)
            VALUES($n, $c, $min, $max);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$n", pos.Name.Trim());
        cmd.Parameters.AddWithValue("$c", pos.Category.Trim());
        cmd.Parameters.AddWithValue("$min", pos.SalaryMin);
        cmd.Parameters.AddWithValue("$max", pos.SalaryMax);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Update(Position pos)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE positions
            SET name = $n, category = $c, salary_min = $min, salary_max = $max
            WHERE id = $id
            """;
        cmd.Parameters.AddWithValue("$n", pos.Name.Trim());
        cmd.Parameters.AddWithValue("$c", pos.Category.Trim());
        cmd.Parameters.AddWithValue("$min", pos.SalaryMin);
        cmd.Parameters.AddWithValue("$max", pos.SalaryMax);
        cmd.Parameters.AddWithValue("$id", pos.Id);
        cmd.ExecuteNonQuery();
    }

    public void Delete(int id)
    {
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM positions WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }
}
