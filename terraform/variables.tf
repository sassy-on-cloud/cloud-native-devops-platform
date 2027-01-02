variable "aws_region" {
  description = "AWS region where the CloudOps platform will be deployed"
  type        = string
  default     = "ap-south-1"
}

variable "project_name" {
  description = "Project name used for AWS resource naming and tagging"
  type        = string
  default     = "cloud-native-devops-platform"
}

variable "environment" {
  description = "Deployment environment"
  type        = string
  default     = "learning"
}

variable "acm_certificate_arn" {
  description = "ARN of an existing, validated ACM certificate in aws_region; empty keeps the existing HTTP-only listener behavior"
  type        = string
  default     = ""

  validation {
    condition     = var.acm_certificate_arn == "" || can(regex("^arn:[^:]+:acm:[^:]+:[0-9]{12}:certificate/.+$", var.acm_certificate_arn))
    error_message = "acm_certificate_arn must be empty or a valid ACM certificate ARN."
  }
}

variable "enable_database" {
  description = "Whether to create the optional private RDS PostgreSQL database and its networking resources"
  type        = bool
  default     = false
}

variable "database_name" {
  description = "Initial PostgreSQL database name"
  type        = string
  default     = "cloudops"

  validation {
    condition     = can(regex("^[A-Za-z][A-Za-z0-9]{0,62}$", var.database_name))
    error_message = "database_name must start with a letter and contain only letters and numbers (up to 63 characters)."
  }
}

variable "database_master_username" {
  description = "RDS PostgreSQL master username; RDS manages its password"
  type        = string
  default     = "cloudops_admin"

  validation {
    condition     = can(regex("^[A-Za-z][A-Za-z0-9]{0,15}$", var.database_master_username))
    error_message = "database_master_username must start with a letter and contain only letters and numbers (up to 16 characters)."
  }
}

variable "database_engine_version" {
  description = "RDS PostgreSQL major or major.minor engine version; verify availability in aws_region"
  type        = string
  default     = "16"

  validation {
    condition     = can(regex("^[0-9]+(\\.[0-9]+)?$", var.database_engine_version))
    error_message = "database_engine_version must use a major or major.minor format such as 16 or 16.6."
  }
}

variable "database_instance_class" {
  description = "RDS PostgreSQL instance class"
  type        = string
  default     = "db.t4g.micro"

  validation {
    condition     = can(regex("^db\\.[a-z0-9]+\\.[a-z0-9]+$", var.database_instance_class))
    error_message = "database_instance_class must be an RDS DB instance class such as db.t4g.micro."
  }
}

variable "database_allocated_storage" {
  description = "Initial RDS storage allocation in GiB"
  type        = number
  default     = 20

  validation {
    condition     = var.database_allocated_storage >= 20 && var.database_allocated_storage <= 65536 && floor(var.database_allocated_storage) == var.database_allocated_storage
    error_message = "database_allocated_storage must be between 20 and 65536 GiB."
  }
}

variable "database_max_allocated_storage" {
  description = "Maximum autoscaled RDS storage in GiB"
  type        = number
  default     = 100

  validation {
    condition     = var.database_max_allocated_storage >= var.database_allocated_storage && var.database_max_allocated_storage <= 65536 && floor(var.database_max_allocated_storage) == var.database_max_allocated_storage
    error_message = "database_max_allocated_storage must be at least database_allocated_storage and no more than 65536 GiB."
  }
}

variable "database_backup_retention_days" {
  description = "RDS automated backup retention period in days; zero disables automated backups"
  type        = number
  default     = 7

  validation {
    condition     = var.database_backup_retention_days >= 0 && var.database_backup_retention_days <= 35 && floor(var.database_backup_retention_days) == var.database_backup_retention_days
    error_message = "database_backup_retention_days must be between 0 and 35."
  }
}

variable "database_multi_az" {
  description = "Whether to enable a higher-availability Multi-AZ RDS deployment"
  type        = bool
  default     = false
}

variable "database_deletion_protection" {
  description = "Whether to protect the RDS database from accidental deletion"
  type        = bool
  default     = true
}

variable "database_final_snapshot_identifier" {
  description = "Unique identifier for the final snapshot created when Terraform deletes the RDS database"
  type        = string
  default     = "cloud-native-devops-platform-final-snapshot"

  validation {
    condition     = length(var.database_final_snapshot_identifier) >= 1 && length(var.database_final_snapshot_identifier) <= 255 && can(regex("^[A-Za-z]([A-Za-z0-9-]*[A-Za-z0-9])?$", var.database_final_snapshot_identifier))
    error_message = "database_final_snapshot_identifier must start with a letter, end with a letter or number, and contain only letters, numbers, or hyphens."
  }
}
