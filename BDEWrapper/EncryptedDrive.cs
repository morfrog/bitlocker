using System;
using System.Collections.Generic;
using System.Management;

namespace BDEWrapper
{
	/// <summary>
	/// A wrapper for a Win32_EncryptableVolume instance 
	/// </summary>
	public class EncryptedDrive
    {
        // Internal properties
        /// <summary>
        /// A unique identifier for the volume on this system. Use this to associate a volume with other WMI provider classes, for example, Win32_Volume.
        /// </summary>
        private string m_sDeviceID;
        //private string m_sDriveLetter;
        //private string m_sPersistentVolumeID;
        //private int m_iProtectionStatus;
        private ManagementObject m_oWMIObj;

        /// <summary>
        /// For tests, which override the members instead of connecting to WMI.
        /// </summary>
        internal EncryptedDrive()
        {
        }

        /// <param name="PersistentVolumeID">A persistent identifier for the volume on this system. This identifier is exclusive to Win32_EncryptableVolume.</param>
        public EncryptedDrive(string DeviceID)
        {
            // store the persistence volume id
            this.m_sDeviceID = DeviceID.Trim();   
     
            // call the setup method
            this.connectToObject("localhost");
        }

        /// <param name="PersistentVolumeID">A persistent identifier for the volume on this system. This identifier is exclusive to Win32_EncryptableVolume.</param>
        /// <param name="MachineName">The machine on which the object exists.</param>
        public EncryptedDrive(string DeviceID, string MachineName)
        {
            // store the persistence volume id
            this.m_sDeviceID = DeviceID.Trim();   

            // call the setup method
            this.connectToObject(MachineName);
        }

        

        /// <summary>
        /// A unique identifier for the volume on this system. Use this to associate a volume with other WMI provider classes, for example, Win32_Volume.
        /// </summary>
        public virtual string DeviceID
        {
            get
            {
                return (string)m_oWMIObj["DeviceID"];
            }
        }

        /// <summary>
        /// The drive letter of the volume. This identifier can be used to associate a volume with other WMI provider classes, for example Win32_Volume.
        /// </summary>
        /// <remarks>For volumes without drive letters, this value is NULL.</remarks>
        public virtual string DriveLetter
        {
            get
            {
                return (string)m_oWMIObj["DriveLetter"];
            }
        }

        /// <summary>
        /// Gets whether the contents of the volume are accessible from the currently running operating system.
        /// </summary>
        public virtual LockedStatus LockStatus
        {
            get
            {
                // setup return object
                ManagementBaseObject oResults;
                // execute the method
                if (ExecuteMethod("GetLockStatus", m_oWMIObj.GetMethodParameters("GetLockStatus"), out oResults) ==
                    OperationResults.S_OK)
                {
                    LockedStatus iLockStatus = (LockedStatus)((uint)oResults["LockStatus"]);
                    oResults = null;
                    return iLockStatus;
                }
                // throw an exception
                throw new ArgumentException("The returned an unknown result.");
            }
        }

        /// <summary>
        /// A persistent identifier for the volume on this system. This identifier is exclusive to Win32_EncryptableVolume.
        /// </summary>
        public virtual string PersistentVolumeID
        {
            get
            {
                return (string)m_oWMIObj["PersistentVolumeID"];
            }
        }

        /// <summary>
        /// The status of the volume, whether or not BitLocker is protecting the volume.
        /// </summary>
        /// <remarks>It is possible for the protection status to change state between instantiation and when you check the value. To check the value of the ProtectionStatus property in real time, use the GetProtectionStatus method.</remarks>
        public virtual ProtectionStatus ProtectionStatus
        {
            get
            {
                // get the most current status
                ManagementBaseObject oResults;
                if (ExecuteMethod("GetProtectionStatus", m_oWMIObj.GetMethodParameters("GetProtectionStatus"), out oResults) == OperationResults.S_OK)
                {
                    return (ProtectionStatus)((uint)oResults["ProtectionStatus"]);
                }
                else
                {
                    return ProtectionStatus.ProtectionUnknown;
                }
            }
        }

        /// <summary>
        /// Gets a list of key protectors that are associated with this instance
        /// </summary>
        public virtual List<KeyProtector> KeyProtectors
        {
            get
            {
                // get a current list of objects
                ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("GetKeyProtectors");
                oInParams["KeyProtectorType"] = 0;
                ManagementBaseObject oResults;
                if (ExecuteMethod("GetKeyProtectors", oInParams, out oResults) == OperationResults.S_OK)
                {
                    string[] szKeyProtectors = (string[])oResults["VolumeKeyProtectorID"] ?? new string[0];
                    // loop each object
                    List<KeyProtector> oProtectors = new List<KeyProtector>();
                    foreach (string sProtector in szKeyProtectors)
                    {
                        KeyProtector oProtector = new KeyProtector(this, sProtector);
                        oProtectors.Add(oProtector);
                    }
                    // release and return to caller
                    oInParams = null;
                    oResults = null;
                    szKeyProtectors = null;
                    return oProtectors;
                }
                return new List<KeyProtector>();
            }
        }

        /// <summary>
        /// Obtains an instance of the WMI object
        /// </summary>
        /// <param name="HostName">The hostname to connect to</param>
        private void connectToObject(string HostName)
        {
            // setup the management path object
            ManagementPath oWMIPath = new ManagementPath();
            oWMIPath.Server = HostName;
            oWMIPath.NamespacePath = @"root\CIMV2\Security\MicrosoftVolumeEncryption";

            // setup the relative path
            oWMIPath.RelativePath = String.Format("Win32_EncryptableVolume.DeviceID='{0}'", m_sDeviceID);

            // setup the connection object as we have to request special authentication
            ConnectionOptions oWMIConnOptions = new ConnectionOptions();
            oWMIConnOptions.Authentication = AuthenticationLevel.PacketPrivacy;

            // bind everything together in a scope
            ManagementScope oWMIScope = new ManagementScope(oWMIPath, oWMIConnOptions);

            // get an instance of the WMI object
            m_oWMIObj = new ManagementObject(oWMIScope, oWMIPath, null);

            // return to caller
            return;
        }

        internal OperationResults ExecuteMethod(string MethodName, object[] MethodParams, out ManagementBaseObject OutputParameters)
        {
            // invoke the method
            ManagementBaseObject outParams = (ManagementBaseObject)m_oWMIObj.InvokeMethod(
                MethodName, MethodParams);

            // read the return code and copy the results to the output variable
            OperationResults rtnCode = (OperationResults)((uint)outParams["returnValue"]);
            OutputParameters = outParams;

            // return to caller
            return rtnCode;
        }

        internal virtual OperationResults ExecuteMethod(string MethodName, ManagementBaseObject InParams, out ManagementBaseObject OutputParameters)
        {
            // invoke the method
            ManagementBaseObject outParams = m_oWMIObj.InvokeMethod(
                MethodName, InParams, null);

            // read the return code and copy the results to the output variable
            OperationResults rtnCode = (OperationResults)((uint)outParams["returnValue"]);
            OutputParameters = outParams;
            
            // return to caller
            return rtnCode;
        }

        internal virtual ManagementBaseObject GetMethodInputParameters(string MethodName)
        {
            return m_oWMIObj.GetMethodParameters(MethodName);
        }


        /// <summary>
        /// Gets the encryption state of the volume. Fails with FVE_E_LOCKED_VOLUME while the volume is locked.
        /// </summary>
        /// <param name="Status">The encryption state; only meaningful when the result is S_OK.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults GetConversionStatus(out ConversionStatus Status)
        {
            ManagementBaseObject oResults;
            OperationResults iResult = ExecuteMethod("GetConversionStatus", m_oWMIObj.GetMethodParameters("GetConversionStatus"), out oResults);
            Status = iResult == OperationResults.S_OK
                ? (ConversionStatus)((uint)oResults["ConversionStatus"])
                : ConversionStatus.FullyDecrypted;
            return iResult;
        }

        /// <summary>
        /// Unlocks the volume with its passphrase.
        /// </summary>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults UnlockWithPassphrase(string Passphrase)
        {
            ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("UnlockWithPassphrase");
            oInParams["Passphrase"] = Passphrase;
            ManagementBaseObject oResults;
            return ExecuteMethod("UnlockWithPassphrase", oInParams, out oResults);
        }

        /// <summary>
        /// Unlocks the volume with its 48-digit recovery password.
        /// </summary>
        /// <param name="NumericalPassword">Eight groups of six digits, separated by hyphens.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults UnlockWithNumericalPassword(string NumericalPassword)
        {
            ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("UnlockWithNumericalPassword");
            oInParams["NumericalPassword"] = NumericalPassword;
            ManagementBaseObject oResults;
            return ExecuteMethod("UnlockWithNumericalPassword", oInParams, out oResults);
        }

        /// <summary>
        /// Gets whether Windows has a key saved to unlock this volume automatically. Fails for the operating system volume.
        /// </summary>
        /// <param name="Enabled">Whether automatic unlocking is on; only meaningful when the result is S_OK.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults IsAutoUnlockEnabled(out bool Enabled)
        {
            ManagementBaseObject oResults;
            OperationResults iResult = ExecuteMethod("IsAutoUnlockEnabled", m_oWMIObj.GetMethodParameters("IsAutoUnlockEnabled"), out oResults);
            Enabled = iResult == OperationResults.S_OK && (bool)oResults["IsAutoUnlockEnabled"];
            return iResult;
        }

        /// <summary>
        /// Deletes the key Windows saved to unlock this volume automatically. The volume stays encrypted and is not locked by this.
        /// </summary>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults DisableAutoUnlock()
        {
            ManagementBaseObject oResults;
            return ExecuteMethod("DisableAutoUnlock", m_oWMIObj.GetMethodParameters("DisableAutoUnlock"), out oResults);
        }

        /// <summary>
        /// Dismounts and locks the volume.
        /// </summary>
        /// <param name="ForceDismount">Whether to dismount even if files on the volume are open.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults Lock(bool ForceDismount)
        {
            ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("Lock");
            oInParams["ForceDismount"] = ForceDismount;
            ManagementBaseObject oResults;
            return ExecuteMethod("Lock", oInParams, out oResults);
        }

        /// <summary>
        /// Secures the volume's encryption key with a specially formatted 48-digit password
        /// </summary>
        /// <param name="VolumeKeyProtectorID">After execution, assigns the new volume key protector ID.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults ProtectKeyWithNumericalPassword(out string VolumeKeyProtectorID)
        {
            ManagementBaseObject oResults;
            OperationResults iResult =  ExecuteMethod("ProtectKeyWithNumericalPassword", m_oWMIObj.GetMethodParameters("ProtectKeyWithNumericalPassword"), out oResults);
            VolumeKeyProtectorID = (string)oResults["VolumeKeyProtectorID"];
            return iResult;
        }

        /// <summary>
        /// Adds a passphrase that can unlock the volume. Existing key protectors keep working.
        /// </summary>
        /// <param name="VolumeKeyProtectorID">After execution, assigns the new volume key protector ID.</param>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults ProtectKeyWithPassphrase(string Passphrase, out string VolumeKeyProtectorID)
        {
            ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("ProtectKeyWithPassphrase");
            oInParams["Passphrase"] = Passphrase;
            ManagementBaseObject oResults;
            OperationResults iResult = ExecuteMethod("ProtectKeyWithPassphrase", oInParams, out oResults);
            VolumeKeyProtectorID = (string)oResults["VolumeKeyProtectorID"];
            return iResult;
        }

        /// <summary>
        /// Saves all external keys and related information that is needed for recovery to the Active Directory.
        /// </summary>
        /// <returns>The Win32 return code</returns>
        public virtual OperationResults BackupRecoveryInformationToActiveDirectory()
        {
            OperationResults iResults = OperationResults.S_OK;
            // loop each numerical key protector
            foreach (KeyProtector oKeyProtector in KeyProtectors)
            {
                if (oKeyProtector.Type == KeyProtectorType.NumericalPassword)
                {
                    ManagementBaseObject oOutput;
                    ManagementBaseObject oInParams = m_oWMIObj.GetMethodParameters("BackupRecoveryInformationToActiveDirectory");
                    oInParams["VolumeKeyProtectorID"] = oKeyProtector.VolumeKeyProtectorID;
                    OperationResults iIndResults = ExecuteMethod("BackupRecoveryInformationToActiveDirectory",
                        oInParams, out oOutput);
                    if (iIndResults != OperationResults.S_OK)
                        iResults = iIndResults;
                }
            }
            
            // release and return
            return iResults;
        }

    }
}
