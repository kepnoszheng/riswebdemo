// RIS Web Demo · 少量页面交互，不引入任何前端框架

document.addEventListener('DOMContentLoaded', function () {
    // 表单提交后禁用按钮，避免重复提交（预约、完成检查等 POST 尤其重要）
    document.querySelectorAll('form[method="post"]').forEach(function (form) {
        form.addEventListener('submit', function () {
            var buttons = form.querySelectorAll('button[type="submit"]');
            buttons.forEach(function (btn) {
                setTimeout(function () {
                    btn.disabled = true;
                    btn.dataset.originalText = btn.textContent;
                    btn.textContent = '处理中…';
                }, 0);
            });
        });
    });

    // 选择检查项目时，自动带出默认设备
    var itemSelect = document.querySelector('select[name="examItemId"]');
    var modalitySelect = document.querySelector('select[name="modalityId"]');
    if (itemSelect && modalitySelect) {
        itemSelect.addEventListener('change', function () {
            var option = itemSelect.options[itemSelect.selectedIndex];
            var modalityId = option ? option.getAttribute('data-modality') : null;
            if (modalityId) {
                modalitySelect.value = modalityId;
            }
        });
    }
});
