# Device Discovery View

## Objective

Create a .NET MAUI MVVM view that discovers compatible devices on the local network, displays the discovered devices in an `SfComboBox`, and loads the selected device in a `WebView`.

The application must remain responsive during scanning by using asynchronous, parallel network requests and provide progress reporting, cancellation, and user-friendly error handling.

---

# Layout

Use a two-row `Grid`.

## Row 0 – Device Discovery

Arrange the controls horizontally.

### Components

* `SfComboBox`

  * Bound to `ObservableCollection<DeviceInfo> Devices`
  * Selected item bound to `SelectedDevice`
  * Displays `DeviceInfo.DisplayName`
* `SfButton`

  * Text: **Scan**
  * Bound to `ScanCommand`

Example:

```text
+--------------------------------------------------------------+
| SfComboBox                               |  Scan Button      |
+--------------------------------------------------------------+
```

---

## Row 1 – Device Viewer

### Components

* `WebView`

The `WebView` occupies all remaining space.

When a device is selected, navigate the `WebView` to:

```text
http://<SelectedDevice.IPAddress>/
```

Example:

```text
+--------------------------------------------------------------+
| SfComboBox                               |  Scan Button      |
+--------------------------------------------------------------+
|                                                              |
|                                                              |
|                          WebView                             |
|                                                              |
|                                                              |
+--------------------------------------------------------------+
```

---

# MVVM

## Model

Create a `DeviceInfo` class.

### Properties

* `string IPAddress`
* `string DisplayName`

`DisplayName` may simply return the IP address.

---

## ViewModel

### Properties

* `ObservableCollection<DeviceInfo> Devices`
* `DeviceInfo? SelectedDevice`
* `bool IsScanning`

### Commands

* `ScanCommand`
* `CancelScanCommand`

---

# Device Discovery

When the user presses **Scan**:

1. Clear the existing `Devices` collection.
2. Determine the local IPv4 address.
3. Determine the subnet mask.
4. Generate all valid host IP addresses within the subnet.
5. Display the scan progress popup.
6. Scan all hosts asynchronously using parallel HTTP requests.
7. Use a configurable request timeout (default **500–1000 ms**).
8. Use a configurable maximum degree of parallelism.
9. Support cancellation using a `CancellationToken`.

For each candidate IP address:

1. Send an HTTP GET request to:

   ```text
   http://<candidate-ip>/
   ```

2. If the request succeeds:

  * Read the returned web content.
  * Search the returned content for a valid IPv4 address.
  * If a valid IP address is found:

    * Create a `DeviceInfo`.
    * Add it to the discovered device list.
  * Ignore responses that do not contain a valid IP address.

When the scan completes:

* Remove duplicate devices.
* Populate the `ObservableCollection<DeviceInfo>`.
* Automatically select the first discovered device.
* Close the progress popup.

Only the discovered device list is retained.

The HTML returned during discovery is **never cached**.

---

# Device Selection

The `SfComboBox` is bound to `ObservableCollection<DeviceInfo>`.

When `SelectedDevice` changes:

1. Navigate the `WebView` to:

   ```text
   http://<SelectedDevice.IPAddress>/
   ```

2. Display the selected device's web interface.

Changing the selection must **not** perform another network scan.

---

# Scan Progress

Display a `CommunityToolkit.Maui` popup while the scan is running.

## Popup Contents

* `SfCircularProgressBar`
* Percentage displayed in the center of the circular progress bar
* Status label
* Devices found label
* **Cancel** button

Example:

```text
          ○
        65%

Scanning 165 of 254 hosts

Devices found: 7

[ Cancel ]
```

## Progress Updates

Update the popup after each processed host.

Calculate the progress as:

```text
Progress = (ProcessedHosts / TotalHosts) * 100
```

Update the following in real time:

* Circular progress value
* Percentage displayed in the center
* Current host count
* Total host count
* Number of discovered devices

Example:

* **65%**
* Scanning **165 of 254** hosts
* **7** devices discovered

## Popup Behavior

* Show the popup immediately before scanning starts.
* Allow the user to cancel the scan using a `CancellationToken`.
* Close the popup automatically when:

  * The scan completes.
  * The scan is cancelled.
  * An unexpected error occurs.

If cancelled:

* Stop all pending HTTP requests.
* Keep all devices already discovered.
* Populate the `Devices` collection with the partial results.

---

# Error Handling

Display all user-facing errors using a `CommunityToolkit.Maui` popup.

## Popup Contents

* Error title
* User-friendly error message
* **OK** button

Display the popup when:

* No network connection is available.
* Unable to determine the local IP address.
* Unable to determine the subnet mask.
* The network scan fails.
* No compatible devices are discovered.
* The selected device cannot be reached.
* The `WebView` fails to load.
* An unexpected exception occurs.

## Requirements

* Close the progress popup before displaying the error popup.
* Display only one popup at a time.
* Log complete exception details.
* Display only user-friendly messages.
* Allow the user to retry after dismissing the popup.

---

# Performance Requirements

* Keep the UI responsive throughout the scan.
* Never block the UI thread.
* Perform all network operations asynchronously.
* Scan hosts in parallel.
* Make the request timeout configurable.
* Make the maximum degree of parallelism configurable.
* Support cancellation at any time.
* Dispose all HTTP resources correctly.
* Prevent multiple scans from running simultaneously.

---

# Validation Rules

A device is considered valid only if:

* The HTTP request succeeds.
* The returned web content contains a valid IPv4 address.
* The extracted IP address is unique.

Ignore:

* Connection failures.
* Timeouts.
* Invalid responses.
* Duplicate IP addresses.

---

# Caching

Cache **only** the list of discovered devices (`ObservableCollection<DeviceInfo>`).

Do **not** cache:

* HTML content.
* HTTP responses.
* Web pages.
* `WebView` content.

When the view is opened:

* Populate the `SfComboBox` using the cached device list if available.
* Perform a new network scan only when the user presses **Scan**.

---

# Future Enhancements

* Display friendly device names when available.
* Display firmware version and model information.
* Sort devices by IP address or friendly name.
* Add filtering/search support to the `SfComboBox`.
* Remember the last selected device between application sessions.
* Support discovery across multiple network interfaces.
* Display device online/offline status.
* Display response time for each discovered device.
